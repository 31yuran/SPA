using Comments.Application.Attachments;
using Comments.Application.Captcha;
using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Events;
using Comments.Application.Comments.Interfaces;
using Comments.Application.Comments.Services;
using Comments.Application.Security;
using Comments.Domain.Entities;
using Comments.Domain.Enums;
using Comments.Infrastructure.Attachments;
using Microsoft.EntityFrameworkCore;
using System.Text;

namespace Comments.UnitTests.Comments;

public class CommentServiceTests
{
    [Fact]
    public async Task CreateAsync_ReturnsValidationFailureWithoutConsumingCaptcha_WhenFieldsInvalid()
    {
        var captcha = new FakeCaptchaService(isValid: true);
        var repository = new FakeCommentRepository();
        var storage = new FakeAttachmentStorage();
        var service = CreateService(repository, captcha, storage);

        var command = CreateValidCommand();
        command.UserName = "Bad User!";
        command.Email = "not-an-email";
        command.HomePage = "javascript:alert(1)";

        var result = await service.CreateAsync(command);

        Assert.False(result.Succeeded);
        Assert.False(result.ParentNotFound);
        Assert.True(result.Errors.ContainsKey("userName"));
        Assert.True(result.Errors.ContainsKey("email"));
        Assert.True(result.Errors.ContainsKey("homePage"));
        Assert.Equal(0, captcha.ValidateCalls);
        Assert.Equal(0, repository.AddCalls);
    }

    [Fact]
    public async Task CreateAsync_FailsAndDoesNotSave_WhenCaptchaInvalid()
    {
        var captcha = new FakeCaptchaService(isValid: false);
        var repository = new FakeCommentRepository();
        var storage = new FakeAttachmentStorage();
        var service = CreateService(repository, captcha, storage);

        var result = await service.CreateAsync(CreateValidCommand());

        Assert.False(result.Succeeded);
        Assert.True(result.Errors.ContainsKey("captchaCode"));
        Assert.Equal(1, captcha.ValidateCalls);
        Assert.Equal(0, repository.AddCalls);
        Assert.Empty(storage.SavedFiles);
    }

    [Fact]
    public async Task CreateAsync_ReturnsParentNotFound_WhenParentDoesNotExist()
    {
        var captcha = new FakeCaptchaService(isValid: true);
        var repository = new FakeCommentRepository();
        var storage = new FakeAttachmentStorage();
        var service = CreateService(repository, captcha, storage);

        var command = CreateValidCommand();
        command.ParentId = Guid.NewGuid();
        var result = await service.CreateAsync(command);

        Assert.False(result.Succeeded);
        Assert.True(result.ParentNotFound);
        Assert.Equal(0, repository.AddCalls);
    }

    [Fact]
    public async Task CreateAsync_PersistsRootCommentWithTextAttachmentAndSanitizedHtml()
    {
        var captcha = new FakeCaptchaService(isValid: true);
        var repository = new FakeCommentRepository();
        var storage = new FakeAttachmentStorage();
        var service = CreateService(repository, captcha, storage);

        var txtBytes = Encoding.UTF8.GetBytes("Sample note");
        await using var txtStream = new MemoryStream(txtBytes);

        var command = CreateValidCommand();
        command.Text = "<strong>Hello</strong> & world";
        command.Attachment = new UploadedAttachmentInput
        {
            ContentStream = txtStream,
            FileName = "note.txt",
            ContentType = "text/plain",
            SizeBytes = txtBytes.Length
        };

        var result = await service.CreateAsync(command);

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Comment);
        Assert.Equal("<strong>Hello</strong> &amp; world", result.Comment.SanitizedHtml);
        Assert.Equal(0, result.Comment.Depth);
        Assert.NotNull(result.Comment.Attachment);
        Assert.Equal(AttachmentType.Text, result.Comment.Attachment.Type);
        Assert.Equal($"/api/attachments/{result.Comment.Attachment.Id}", result.Comment.Attachment.Url);
        Assert.Single(storage.SavedFiles);
        Assert.Equal(1, repository.AddCalls);
    }

    [Fact]
    public async Task CreateAsync_ComputesReplyRootIdAndDepthFromParent()
    {
        var captcha = new FakeCaptchaService(isValid: true);
        var repository = new FakeCommentRepository();
        var storage = new FakeAttachmentStorage();

        var root = new Comment
        {
            AuthorId = Guid.NewGuid(),
            RawText = "Root",
            SanitizedHtml = "Root",
            Depth = 0
        };
        var parentReply = new Comment
        {
            AuthorId = Guid.NewGuid(),
            ParentId = root.Id,
            RootId = root.Id,
            RawText = "First",
            SanitizedHtml = "First",
            Depth = 1
        };
        repository.StoredComments[parentReply.Id] = parentReply;

        var service = CreateService(repository, captcha, storage);

        var command = CreateValidCommand();
        command.ParentId = parentReply.Id;
        var result = await service.CreateAsync(command);

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Comment);
        Assert.Equal(parentReply.Id, result.Comment.ParentId);
        Assert.Equal(root.Id, result.Comment.RootId);
        Assert.Equal(2, result.Comment.Depth);
    }

    [Fact]
    public async Task CreateAsync_DeletesSavedAttachmentFile_WhenRepositorySaveFails()
    {
        var captcha = new FakeCaptchaService(isValid: true);
        var repository = new FakeCommentRepository { ThrowOnAdd = true };
        var storage = new FakeAttachmentStorage();
        var service = CreateService(repository, captcha, storage);

        var txtBytes = "rollback test"u8.ToArray();
        await using var txtStream = new MemoryStream(txtBytes);

        var command = CreateValidCommand();
        command.Attachment = new UploadedAttachmentInput
        {
            ContentStream = txtStream,
            FileName = "rollback.txt",
            ContentType = "text/plain",
            SizeBytes = txtBytes.Length
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(command));

        Assert.Single(storage.SavedFiles);
        Assert.Single(storage.DeletedFiles);
        Assert.Equal(storage.SavedFiles[0], storage.DeletedFiles[0]);
    }

    [Fact]
    public async Task GetCommentsAsync_NormalizesPageAndPageSizeBounds()
    {
        var repository = new FakeCommentRepository();
        var service = CreateService(repository, new FakeCaptchaService(true), new FakeAttachmentStorage());

        await service.GetCommentsAsync(CommentSortField.CreatedAt, SortDirection.Desc, page: -5, pageSize: 0);
        Assert.Equal(1, repository.LastPage);
        Assert.Equal(CommentService.DefaultPageSize, repository.LastPageSize);

        await service.GetCommentsAsync(CommentSortField.UserName, SortDirection.Asc, page: 2, pageSize: 500);
        Assert.Equal(2, repository.LastPage);
        Assert.Equal(CommentService.MaxPageSize, repository.LastPageSize);
    }

    [Fact]
    public async Task CreateAsync_InvalidatesCache_WhenCommentSaved()
    {
        var cache = new FakeCommentsCache();
        var service = CreateService(new FakeCommentRepository(), new FakeCaptchaService(true), new FakeAttachmentStorage(), cache);

        var result = await service.CreateAsync(CreateValidCommand());

        Assert.True(result.Succeeded);
        Assert.Equal(1, cache.InvalidateCalls);
    }

    [Fact]
    public async Task CreateAsync_DoesNotInvalidateCache_WhenValidationFails()
    {
        var cache = new FakeCommentsCache();
        var service = CreateService(new FakeCommentRepository(), new FakeCaptchaService(false), new FakeAttachmentStorage(), cache);

        var result = await service.CreateAsync(CreateValidCommand());

        Assert.False(result.Succeeded);
        Assert.Equal(0, cache.InvalidateCalls);
    }


    private static CommentService CreateService(
        FakeCommentRepository repository,
        FakeCaptchaService captchaService,
        FakeAttachmentStorage storage,
        FakeCommentsCache? commentsCache = null) =>
        new(
            repository,
            captchaService,
            new XhtmlCommentValidator(),
            new ImageAttachmentProcessor(),
            new TextAttachmentProcessor(),
            storage,
            commentsCache ?? new FakeCommentsCache(),
            new FakeEventPublisher());

    private static CreateCommentCommand CreateValidCommand() =>
        new()
        {
            UserName = "User123",
            Email = "user@example.com",
            HomePage = "https://example.com",
            CaptchaId = Guid.NewGuid(),
            CaptchaCode = "ABC123",
            Text = "Valid comment text",
            ParentId = null,
            IpAddress = "127.0.0.1",
            UserAgent = "TestAgent/1.0",
            Attachment = null
        };

    private class FakeCaptchaService : ICaptchaService
    {
        private readonly bool _isValid;

        public FakeCaptchaService(bool isValid)
        {
            _isValid = isValid;
        }

        public int ValidateCalls { get; private set; }

        public CaptchaChallenge Generate() =>
            new(Guid.NewGuid(), "data:image/png;base64,AA==", DateTime.UtcNow.AddMinutes(5));

        public bool ValidateAndConsume(Guid captchaId, string userInput)
        {
            ValidateCalls++;
            return _isValid;
        }
    }

    private class FakeAttachmentStorage : IAttachmentStorage
    {
        public List<string> SavedFiles { get; } = new();
        public List<string> DeletedFiles { get; } = new();

        public Task<string> SaveAsync(byte[] content, string fileExtension, CancellationToken cancellationToken = default)
        {
            var name = $"{Guid.NewGuid():N}{fileExtension}";
            SavedFiles.Add(name);
            return Task.FromResult(name);
        }

        public Task<Stream?> OpenReadAsync(string storedFileName, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream?>(null);

        public Task DeleteIfExistsAsync(string storedFileName, CancellationToken cancellationToken = default)
        {
            DeletedFiles.Add(storedFileName);
            return Task.CompletedTask;
        }
    }

    private class FakeCommentRepository : ICommentRepository
    {
        public Dictionary<Guid, Comment> StoredComments { get; } = new();
        public int AddCalls { get; private set; }
        public bool ThrowOnAdd { get; set; }
        public int LastPage { get; private set; }
        public int LastPageSize { get; private set; }

        public Task<PagedResult<CommentDto>> GetPageAsync(
            CommentSortField sortBy,
            SortDirection sortDir,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            LastPage = page;
            LastPageSize = pageSize;
            return Task.FromResult(new PagedResult<CommentDto>
            {
                Items = Array.Empty<CommentDto>(),
                Page = page,
                PageSize = pageSize,
                TotalCount = 0,
                TotalPages = 0
            });
        }

        public Task<Comment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(StoredComments.GetValueOrDefault(id));

        public Task AddAsync(ClientIdentity author, Comment comment, CancellationToken cancellationToken = default)
        {
            AddCalls++;
            if (ThrowOnAdd)
            {
                throw new InvalidOperationException("Simulated DB failure.");
            }

            StoredComments[comment.Id] = comment;
            return Task.CompletedTask;
        }

        public Task<AttachmentDownloadDto?> GetAttachmentByIdAsync(Guid attachmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult<AttachmentDownloadDto?>(null);

        public Task<Comment?> GetByIdWithAuthorAsync(Guid id, CancellationToken cancellationToken = default)=>
            Task.FromResult(StoredComments.GetValueOrDefault(id));
    }

    private class FakeCommentPostProcessQueue: ICommentPostProcessQueue
    {
        private readonly Queue<CommentPostProcessJob> _jobs = new();
        private bool _isCompleted;
        public Task EnqueueAsync(CommentPostProcessJob job, CancellationToken cancellationToken = default)
        {
            if (_isCompleted)
            {
                throw new InvalidOperationException("Queue is completed.");
            }
            _jobs.Enqueue(job);
            return Task.CompletedTask;
        }
        public async Task<CommentPostProcessJob?> DequeueAsync(CancellationToken cancellationToken = default)
        {
            while (_jobs.Count == 0 && !_isCompleted)
            {
                await Task.Delay(50, cancellationToken);
            }

            return _jobs.Count > 0 ? _jobs.Dequeue() : null;
        }
        public void Complete()
        {
            _isCompleted = true;
        }
    }

    private class FakeCommentsCache : ICommentsCache
    {
        public int InvalidateCalls { get; private set; }

        public Task<PagedResult<CommentDto>> GetOrCreateAsync(
            CommentSortField sortBy, SortDirection sortDir
            , int page, int pageSize
            , Func<CancellationToken, Task<PagedResult<CommentDto>>> func
            , CancellationToken cancellationToken = default)
        {
            return func(cancellationToken);
        }

        public Task<PagedResult<CommentDto>> GetOrCreateThreadsAsync(
            CommentSortField sortBy,
            SortDirection sortDir,
            int page,
            int pageSize,
            Func<CancellationToken, Task<PagedResult<CommentDto>>> factory,
            CancellationToken cancellationToken = default) =>
            factory(cancellationToken);

        public void UpdateVersion() => InvalidateCalls++;
    }

    private class FakeEventPublisher : IEventPublisher
    {
        public List<object> PublishedEvents { get; } = new();

        public Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken cancellationToken = default)
        {
            PublishedEvents.Add(domainEvent!);
            return Task.CompletedTask;
        }
    }

}
