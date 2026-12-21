using Comments.Application.Attachments;
using Comments.Application.Captcha;
using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Events;
using Comments.Application.Comments.Interfaces;
using Comments.Application.Security;
using Comments.Domain.Entities;
using Comments.Domain.Enums;
using MailAddress = System.Net.Mail.MailAddress;

namespace Comments.Application.Comments.Services;

public interface ICommentService
{
    Task<PagedResult<CommentDto>> GetCommentsAsync(
        CommentSortField sortBy,
        SortDirection sortDir,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<PagedResult<CommentDto>> FilterCommentsAsync(
        CommentFilter filter,
        CommentSortField sortBy = CommentSortField.CreatedAt,
        SortDirection sortDir = SortDirection.Desc,
        int page = 1,
        int pageSize = CommentService.DefaultPageSize,
        CancellationToken cancellationToken = default);

    PreviewCommentResult Preview(string rawText);

    Task<CreateCommentResult> CreateAsync(
        CreateCommentCommand command,
        CancellationToken cancellationToken = default);

    Task<AttachmentDownloadResult?> GetAttachmentForDownloadAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default);

    Task<int> FillDB(
        int count = 25,
        CancellationToken cancellationToken = default);

    Task DeleteAllAsync(CancellationToken cancellationToken = default);
}

public class CommentService : ICommentService
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;

    private readonly ICommentRepository _commentRepository;
    private readonly ICaptchaService _captchaService;
    private readonly IXhtmlCommentValidator _xhtmlValidator;
    private readonly IImageAttachmentProcessor _imageProcessor;
    private readonly ITextAttachmentProcessor _textProcessor;
    private readonly IAttachmentStorage _attachmentStorage;
    private readonly ICommentsCache _commentsCache;
    private readonly IEventPublisher _eventPublisher;
    private readonly ICommentSearchService? _searchService;

    public CommentService(
        ICommentRepository commentRepository,
        ICaptchaService captchaService,
        IXhtmlCommentValidator xhtmlValidator,
        IImageAttachmentProcessor imageProcessor,
        ITextAttachmentProcessor textProcessor,
        IAttachmentStorage attachmentStorage,
        ICommentsCache commentsCache,
        IEventPublisher eventPublisher,
        ICommentSearchService? searchService = null)
    {
        _commentRepository = commentRepository;
        _captchaService = captchaService;
        _xhtmlValidator = xhtmlValidator;
        _imageProcessor = imageProcessor;
        _textProcessor = textProcessor;
        _attachmentStorage = attachmentStorage;
        _commentsCache = commentsCache;
        _eventPublisher = eventPublisher;
        _searchService = searchService;
    }

    private record PreparedAttachment(
        byte[] Content,
        string ContentType,
        string FileExtension,
        bool IsImage,
        int? Width,
        int? Height,
        string OriginalFileName,
        long SizeBytes);

    public Task<PagedResult<CommentDto>> GetCommentsAsync(
        CommentSortField sortBy, SortDirection sortDir, int page, int pageSize,
        CancellationToken cancellationToken = default)
    {
        var (normalizedPage, normalizedPageSize) = NormalizePaging(page, pageSize);

        return _commentsCache.GetOrCreateAsync(sortBy, sortDir, normalizedPage, normalizedPageSize,
            (ct) => _commentRepository.GetPageAsync(sortBy, sortDir, normalizedPage, normalizedPageSize, ct),
            cancellationToken);
    }

    public Task<PagedResult<CommentDto>> FilterCommentsAsync(
        CommentFilter filter,
        CommentSortField sortBy = CommentSortField.CreatedAt,
        SortDirection sortDir = SortDirection.Desc,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        var (normalizedPage, normalizedPageSize) = NormalizePaging(page, pageSize);
        var normalizedFilter = new CommentFilter
        {
            UserName = NormalizeFilterText(filter.UserName),
            Email = NormalizeFilterText(filter.Email),
            DateFrom = filter.DateFrom,
            DateTo = filter.DateTo
        };

        return _commentRepository.GetFilteredPageAsync(
            normalizedFilter,
            sortBy,
            sortDir,
            normalizedPage,
            normalizedPageSize,
            cancellationToken);
    }

    private static (int Page, int PageSize) NormalizePaging(int page, int pageSize)
    {
        var normalizedPage = page < 1 ? 1 : page;
        var normalizedPageSize = pageSize < 1 ? DefaultPageSize : Math.Min(pageSize, MaxPageSize);
        return (normalizedPage, normalizedPageSize);
    }

    private static string? NormalizeFilterText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public PreviewCommentResult Preview(string rawText)
    {
        var result = _xhtmlValidator.ValidateAndSanitize(rawText);
        return new PreviewCommentResult
        {
            IsValid = result.IsValid,
            SanitizedHtml = result.SanitizedHtml,
            Errors = result.Errors
        };
    }

    public async Task<CreateCommentResult> CreateAsync(
        CreateCommentCommand command,
        CancellationToken cancellationToken = default)
    {
        var fieldErrors = ValidateBasicFields(command);
        if (fieldErrors.Count > 0)
        {
            return CreateCommentResult.ValidationFailure(fieldErrors);
        }

        if (!_captchaService.ValidateAndConsume(command.CaptchaId, command.CaptchaCode))
        {
            return CreateCommentResult.ValidationFailure(SingleError("captchaCode", "Invalid or expired CAPTCHA."));
        }

        var xhtmlResult = _xhtmlValidator.ValidateAndSanitize(command.Text);
        if (!xhtmlResult.IsValid || xhtmlResult.SanitizedHtml is null)
        {
            return CreateCommentResult.ValidationFailure(
                new Dictionary<string, string[]> { ["text"] = xhtmlResult.Errors.ToArray() });
        }

        Comment? parent = null;
        if (command.ParentId.HasValue)
        {
            parent = await _commentRepository.GetByIdAsync(command.ParentId.Value, cancellationToken);
            if (parent is null)
            {
                return CreateCommentResult.NotFoundParent(command.ParentId.Value);
            }
        }

        PreparedAttachment? preparedAttachment = null;
        if (command.Attachment is not null)
        {
            var (attachment, error) = await PrepareAttachmentAsync(command.Attachment, cancellationToken);
            if (error is not null)
            {
                return CreateCommentResult.ValidationFailure(SingleError("attachment", error));
            }

            preparedAttachment = attachment;
        }

        var author = new ClientIdentity
        {
            UserName = command.UserName.Trim(),
            Email = command.Email.Trim(),
            HomePage = string.IsNullOrWhiteSpace(command.HomePage) ? null : command.HomePage.Trim(),
            IpAddress = string.IsNullOrWhiteSpace(command.IpAddress) ? "unknown" : command.IpAddress.Trim(),
            UserAgent = string.IsNullOrWhiteSpace(command.UserAgent) ? "unknown" : command.UserAgent.Trim()
        };

        var comment = new Comment
        {
            AuthorId = author.Id,
            ParentId = parent?.Id,
            RootId = parent is null ? null : (parent.RootId ?? parent.Id),
            RawText = command.Text,
            SanitizedHtml = xhtmlResult.SanitizedHtml,
            Depth = parent is null ? 0 : parent.Depth + 1
        };

        string? storedFileName = null;
        Attachment? domainAttachment = null;

        try
        {
            if (preparedAttachment is not null)
            {
                storedFileName = await _attachmentStorage.SaveAsync(
                    preparedAttachment.Content,
                    preparedAttachment.FileExtension,
                    cancellationToken);

                domainAttachment = new Attachment
                {
                    CommentId = comment.Id,
                    AttachmentType = preparedAttachment.IsImage ? AttachmentType.Image : AttachmentType.Text,
                    OriginalFileName = preparedAttachment.OriginalFileName,
                    StoredFileName = storedFileName,
                    ContentType = preparedAttachment.ContentType,
                    SizeBytes = preparedAttachment.SizeBytes,
                    Width = preparedAttachment.IsImage ? preparedAttachment.Width : null,
                    Height = preparedAttachment.IsImage ? preparedAttachment.Height : null
                };

                comment.Attachment = domainAttachment;
            }

            await _commentRepository.AddAsync(author, comment, cancellationToken);
            //_commentsCache.UpdateVersion(); // moved to event handler

            await _eventPublisher.PublishAsync(
                new CommentCreatedEvent(
                    comment.Id,
                    comment.ParentId,
                    comment.RootId,
                    author.UserName,
                    author.Email,
                    comment.SanitizedHtml,
                    comment.CreatedAt),
                cancellationToken);
        }
        catch
        {
            if (storedFileName is not null)
            {
                await _attachmentStorage.DeleteIfExistsAsync(storedFileName, CancellationToken.None);
            }

            throw;
        }

        var attachmentDto = domainAttachment is null
            ? null
            : new AttachmentDto
            {
                Id = domainAttachment.Id,
                Type = domainAttachment.AttachmentType,
                OriginalFileName = domainAttachment.OriginalFileName,
                ContentType = domainAttachment.ContentType,
                SizeBytes = domainAttachment.SizeBytes,
                Width = domainAttachment.Width,
                Height = domainAttachment.Height,
                Url = $"/api/attachments/{domainAttachment.Id}"
            };

        var dto = new CommentDto
        {
            Id = comment.Id,
            ParentId = comment.ParentId,
            RootId = comment.RootId,
            UserName = author.UserName,
            Email = author.Email,
            HomePage = author.HomePage,
            SanitizedHtml = comment.SanitizedHtml,
            Depth = comment.Depth,
            CreatedAt = comment.CreatedAt,
            Attachment = attachmentDto,
            Replies = Array.Empty<CommentDto>()
        };

        return CreateCommentResult.Success(dto);
    }

    public async Task<AttachmentDownloadResult?> GetAttachmentForDownloadAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        var metadata = await _commentRepository.GetAttachmentByIdAsync(attachmentId, cancellationToken);
        if (metadata is null)
        {
            return null;
        }

        var stream = await _attachmentStorage.OpenReadAsync(metadata.StoredFileName, cancellationToken);
        if (stream is null)
        {
            return null;
        }

        return new AttachmentDownloadResult
        {
            Metadata = metadata,
            Content = stream
        };
    }

    public async Task<int> FillDB(int count = 25, CancellationToken cancellationToken = default)
    {
        var normalizedCount = Math.Clamp(count, 1, 200);
        var baseTime = DateTime.UtcNow;

        string[] sampleTexts =
        {
            "Корневой комментарий <strong>#{0}</strong>: проверка сортировки и пагинации.",
            "Тестовое сообщение <i>#{0}</i> с кодом <code>var id = {0};</code>.",
            "Запись #{0}: ссылка на <a href=\"https://example.com\">документацию</a> и обычный текст.",
            "Комментарий #{0}: проверка отображения списка ветки без вложений."
        };

        var authors = new List<ClientIdentity>(normalizedCount);
        var comments = new List<Comment>(normalizedCount);

        for (var i = 0; i < normalizedCount; i++)
        {
            var number = i + 1;
            var createdAt = baseTime.AddMinutes(-i);
            var rawText = string.Format(sampleTexts[i % sampleTexts.Length], number);
            var validation = _xhtmlValidator.ValidateAndSanitize(rawText);
            var sanitizedHtml = validation.IsValid && validation.SanitizedHtml is not null
                ? validation.SanitizedHtml
                : System.Net.WebUtility.HtmlEncode(rawText);

            var author = new ClientIdentity
            {
                UserName = $"User{number:D2}",
                Email = $"user{number:D2}@example.com",
                HomePage = number % 2 == 0 ? $"https://example.com/users/{number}" : null,
                IpAddress = $"127.0.0.{(i % 250) + 1}",
                UserAgent = "SeedGenerator/1.0",
                CreatedAt = createdAt
            };

            var comment = new Comment
            {
                AuthorId = author.Id,
                ParentId = null,
                RootId = null,
                RawText = rawText,
                SanitizedHtml = sanitizedHtml,
                Depth = 0,
                CreatedAt = createdAt
            };

            authors.Add(author);
            comments.Add(comment);
        }

        await _commentRepository.AddRangeAsync(authors, comments, cancellationToken);
        _commentsCache.UpdateVersion();

        if (_searchService is not null)
        {
            for (var i = 0; i < comments.Count; i++)
            {
                var comment = comments[i];
                var author = authors[i];

                await _searchService.IndexAsync(
                    comment.Id,
                    comment.ParentId,
                    comment.RootId,
                    author.UserName,
                    author.Email,
                    comment.SanitizedHtml,
                    comment.CreatedAt,
                    cancellationToken);
            }
        }

        return normalizedCount;
    }

    public async Task DeleteAllAsync(CancellationToken cancellationToken = default)
    {
        var storedFileNames = await _commentRepository.DeleteAllAsync(cancellationToken);

        foreach (var fileName in storedFileNames)
        {
            if (!string.IsNullOrWhiteSpace(fileName))
            {
                await _attachmentStorage.DeleteIfExistsAsync(fileName, cancellationToken);
            }
        }

        _commentsCache.UpdateVersion();

        if (_searchService is not null)
        {
            await _searchService.DeleteAllAsync(cancellationToken);
        }
    }

    private Dictionary<string, string[]> ValidateBasicFields(CreateCommentCommand command)
    {
        var errors = new Dictionary<string, List<string>>();

        if (string.IsNullOrWhiteSpace(command.UserName))
        {
            AddError(errors, "userName", "User Name is required.");
        }
        else
        {
            var trimmedName = command.UserName.Trim();
            if (trimmedName.Length > 100)
            {
                AddError(errors, "userName", "User Name must not exceed 100 characters.");
            }
            else if (!InputValidationPatterns.UserNameRegex.IsMatch(trimmedName))
            {
                AddError(errors, "userName", "User Name must contain only Latin letters and digits.");
            }
        }

        if (string.IsNullOrWhiteSpace(command.Email))
        {
            AddError(errors, "email", "E-mail is required.");
        }
        else
        {
            var trimmedEmail = command.Email.Trim();
            if (trimmedEmail.Length > 255 || !IsValidEmail(trimmedEmail))
            {
                AddError(errors, "email", "Invalid E-mail format.");
            }
        }

        if (!string.IsNullOrWhiteSpace(command.HomePage))
        {
            var trimmedHomePage = command.HomePage.Trim();
            if (trimmedHomePage.Length > 500 || !_xhtmlValidator.IsValidHttpUrl(trimmedHomePage))
            {
                AddError(errors, "homePage", "Home page must be a valid http:// or https:// URL.");
            }
        }

        if (command.CaptchaId == Guid.Empty)
        {
            AddError(errors, "captchaId", "CaptchaId is required.");
        }

        if (string.IsNullOrWhiteSpace(command.CaptchaCode))
        {
            AddError(errors, "captchaCode", "CAPTCHA code is required.");
        }

        if (string.IsNullOrWhiteSpace(command.Text))
        {
            AddError(errors, "text", "Comment text is required.");
        }

        return errors.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.ToArray());
    }

    private async Task<(PreparedAttachment? Attachment, string? Error)> PrepareAttachmentAsync(
        UploadedAttachmentInput input,
        CancellationToken cancellationToken)
    {
        var originalFileName = Path.GetFileName(input.FileName);
        if (string.IsNullOrWhiteSpace(originalFileName))
        {
            originalFileName = "attachment";
        }

        if (string.Equals(Path.GetExtension(originalFileName), ".txt", StringComparison.OrdinalIgnoreCase))
        {
            var textResult = await _textProcessor.ValidateAndProcessAsync(
                input.ContentStream,
                originalFileName,
                input.SizeBytes,
                cancellationToken);

            if (!textResult.IsValid || textResult.Content is null)
            {
                return (null, textResult.Error ?? "Invalid text attachment.");
            }

            return (new PreparedAttachment(
                textResult.Content,
                textResult.ContentType!,
                textResult.FileExtension!,
                false,
                null,
                null,
                originalFileName,
                textResult.Content.LongLength), null);
        }

        var imageResult = await _imageProcessor.ValidateAndProcessAsync(
            input.ContentStream,
            originalFileName,
            input.SizeBytes,
            cancellationToken);

        if (!imageResult.IsValid || imageResult.Content is null)
        {
            return (null, imageResult.Error ?? "Invalid image attachment.");
        }

        return (new PreparedAttachment(
            imageResult.Content,
            imageResult.ContentType!,
            imageResult.FileExtension!,
            true,
            imageResult.Width,
            imageResult.Height,
            originalFileName,
            imageResult.Content.LongLength), null);
    }

    private static bool IsValidEmail(string email) =>
        MailAddress.TryCreate(email, out var address) &&
        string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase) &&
        address.Host.Contains('.');

    private static void AddError(Dictionary<string, List<string>> errors, string key, string message)
    {
        if (!errors.TryGetValue(key, out var list))
        {
            list = new List<string>();
            errors[key] = list;
        }

        list.Add(message);
    }

    private static Dictionary<string, string[]> SingleError(string key, string message) =>
        new() { [key] = new[] { message } };
}
