using System.Text;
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
using Moq;

namespace Comments.UnitTests.Comments;

public class CommentServiceTests
{
    private readonly Mock<ICommentRepository> _repositoryMock = new();
    private readonly Mock<ICaptchaService> _captchaMock = new();
    private readonly Mock<IAttachmentStorage> _storageMock = new();
    private readonly Mock<ICommentsCache> _cacheMock = new();
    private readonly Mock<IEventPublisher> _eventPublisherMock = new();
    private readonly Mock<ICommentSearchService> _searchServiceMock = new();

    public CommentServiceTests()
    {
        _captchaMock
            .Setup(x => x.ValidateAndConsume(It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(true);

        _storageMock
            .Setup(x => x.SaveAsync(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((byte[] _, string ext, CancellationToken _) => $"{Guid.NewGuid():N}{ext}");

        _cacheMock
            .Setup(x => x.GetOrCreateAsync(
                It.IsAny<CommentSortField>(),
                It.IsAny<SortDirection>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<Func<CancellationToken, Task<PagedResult<CommentDto>>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((
                CommentSortField _,
                SortDirection _,
                int _,
                int _,
                Func<CancellationToken, Task<PagedResult<CommentDto>>> func,
                CancellationToken ct) => func(ct));
    }

    [Fact]
    public async Task CreateAsync_ReturnsValidationFailureWithoutConsumingCaptcha_WhenFieldsInvalid()
    {
        var service = CreateService();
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

        _captchaMock.Verify(x => x.ValidateAndConsume(It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        _repositoryMock.Verify(x => x.AddAsync(It.IsAny<ClientIdentity>(), It.IsAny<Comment>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_FailsAndDoesNotSave_WhenCaptchaInvalid()
    {
        _captchaMock
            .Setup(x => x.ValidateAndConsume(It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(false);

        var service = CreateService();
        var result = await service.CreateAsync(CreateValidCommand());

        Assert.False(result.Succeeded);
        Assert.True(result.Errors.ContainsKey("captchaCode"));

        _captchaMock.Verify(x => x.ValidateAndConsume(It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _repositoryMock.Verify(x => x.AddAsync(It.IsAny<ClientIdentity>(), It.IsAny<Comment>(), It.IsAny<CancellationToken>()), Times.Never);
        _storageMock.Verify(x => x.SaveAsync(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_ReturnsParentNotFound_WhenParentDoesNotExist()
    {
        var service = CreateService();
        var command = CreateValidCommand();
        command.ParentId = Guid.NewGuid();

        var result = await service.CreateAsync(command);

        Assert.False(result.Succeeded);
        Assert.True(result.ParentNotFound);
        _repositoryMock.Verify(x => x.AddAsync(It.IsAny<ClientIdentity>(), It.IsAny<Comment>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_PersistsRootCommentWithTextAttachmentAndSanitizedHtml()
    {
        var service = CreateService();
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

        _storageMock.Verify(x => x.SaveAsync(It.IsAny<byte[]>(), ".txt", It.IsAny<CancellationToken>()), Times.Once);
        _repositoryMock.Verify(x => x.AddAsync(It.IsAny<ClientIdentity>(), It.IsAny<Comment>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_ComputesReplyRootIdAndDepthFromParent()
    {
        var rootId = Guid.NewGuid();
        var parentReply = new Comment
        {
            AuthorId = Guid.NewGuid(),
            ParentId = rootId,
            RootId = rootId,
            RawText = "First",
            SanitizedHtml = "First",
            Depth = 1
        };

        _repositoryMock
            .Setup(x => x.GetByIdAsync(parentReply.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(parentReply);

        var service = CreateService();
        var command = CreateValidCommand();
        command.ParentId = parentReply.Id;

        var result = await service.CreateAsync(command);

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Comment);
        Assert.Equal(parentReply.Id, result.Comment.ParentId);
        Assert.Equal(rootId, result.Comment.RootId);
        Assert.Equal(2, result.Comment.Depth);
    }

    [Fact]
    public async Task CreateAsync_DeletesSavedAttachmentFile_WhenRepositorySaveFails()
    {
        _storageMock
            .Setup(x => x.SaveAsync(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("saved-rollback.txt");

        _repositoryMock
            .Setup(x => x.AddAsync(It.IsAny<ClientIdentity>(), It.IsAny<Comment>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Simulated DB failure."));

        var service = CreateService();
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

        _storageMock.Verify(x => x.DeleteIfExistsAsync("saved-rollback.txt", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetCommentsAsync_NormalizesPageAndPageSizeBounds()
    {
        _repositoryMock
            .Setup(x => x.GetPageAsync(
                It.IsAny<CommentSortField>(),
                It.IsAny<SortDirection>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((CommentSortField _, SortDirection _, int page, int pageSize, CancellationToken _) =>
                new PagedResult<CommentDto> { Page = page, PageSize = pageSize });

        var service = CreateService();

        await service.GetCommentsAsync(CommentSortField.CreatedAt, SortDirection.Desc, page: -5, pageSize: 0);
        _repositoryMock.Verify(x => x.GetPageAsync(
            CommentSortField.CreatedAt,
            SortDirection.Desc,
            1,
            CommentService.DefaultPageSize,
            It.IsAny<CancellationToken>()), Times.Once);

        await service.GetCommentsAsync(CommentSortField.UserName, SortDirection.Asc, page: 2, pageSize: 500);
        _repositoryMock.Verify(x => x.GetPageAsync(
            CommentSortField.UserName,
            SortDirection.Asc,
            2,
            CommentService.MaxPageSize,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task FilterCommentsAsync_NormalizesFilterAndPagingBounds()
    {
        CommentFilter? capturedFilter = null;
        _repositoryMock
            .Setup(x => x.GetFilteredPageAsync(
                It.IsAny<CommentFilter>(),
                It.IsAny<CommentSortField>(),
                It.IsAny<SortDirection>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .Callback<CommentFilter, CommentSortField, SortDirection, int, int, CancellationToken>(
                (filter, _, _, _, _, _) => capturedFilter = filter)
            .ReturnsAsync((CommentFilter _, CommentSortField _, SortDirection _, int page, int pageSize, CancellationToken _) =>
                new PagedResult<CommentDto> { Page = page, PageSize = pageSize });

        var service = CreateService();
        var dateFrom = new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero);

        await service.FilterCommentsAsync(
            new CommentFilter
            {
                UserName = "  Alice  ",
                Email = "   ",
                DateFrom = dateFrom
            },
            CommentSortField.Email,
            SortDirection.Asc,
            page: 0,
            pageSize: 250);

        Assert.NotNull(capturedFilter);
        Assert.Equal("Alice", capturedFilter.UserName);
        Assert.Null(capturedFilter.Email);
        Assert.Equal(dateFrom, capturedFilter.DateFrom);

        _repositoryMock.Verify(x => x.GetFilteredPageAsync(
            It.IsAny<CommentFilter>(),
            CommentSortField.Email,
            SortDirection.Asc,
            1,
            CommentService.MaxPageSize,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_UpdatesCacheVersion_WhenCommentSaved()
    {
        var service = CreateService();

        var result = await service.CreateAsync(CreateValidCommand());

        Assert.True(result.Succeeded);
        _cacheMock.Verify(x => x.UpdateVersion(), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_DoesNotUpdateCacheVersion_WhenValidationFails()
    {
        _captchaMock
            .Setup(x => x.ValidateAndConsume(It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(false);

        var service = CreateService();

        var result = await service.CreateAsync(CreateValidCommand());

        Assert.False(result.Succeeded);
        _cacheMock.Verify(x => x.UpdateVersion(), Times.Never);
    }

    [Fact]
    public async Task FillDB_CreatesRootCommentsWithAllRequiredFieldsAndUpdatesCache()
    {
        List<ClientIdentity>? capturedAuthors = null;
        List<Comment>? capturedComments = null;

        _repositoryMock
            .Setup(x => x.AddRangeAsync(
                It.IsAny<IEnumerable<ClientIdentity>>(),
                It.IsAny<IEnumerable<Comment>>(),
                It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<ClientIdentity>, IEnumerable<Comment>, CancellationToken>((authors, comments, _) =>
            {
                capturedAuthors = authors.ToList();
                capturedComments = comments.ToList();
            })
            .Returns(Task.CompletedTask);

        var service = CreateService();

        var added = await service.FillDB(25);

        Assert.Equal(25, added);
        Assert.NotNull(capturedAuthors);
        Assert.NotNull(capturedComments);
        Assert.Equal(25, capturedAuthors.Count);
        Assert.Equal(25, capturedComments.Count);

        Assert.All(capturedAuthors, author =>
        {
            Assert.NotEqual(Guid.Empty, author.Id);
            Assert.False(string.IsNullOrWhiteSpace(author.UserName));
            Assert.False(string.IsNullOrWhiteSpace(author.Email));
            Assert.False(string.IsNullOrWhiteSpace(author.IpAddress));
            Assert.False(string.IsNullOrWhiteSpace(author.UserAgent));
        });

        Assert.All(capturedComments, comment =>
        {
            Assert.NotEqual(Guid.Empty, comment.Id);
            Assert.NotEqual(Guid.Empty, comment.AuthorId);
            Assert.Null(comment.ParentId);
            Assert.Null(comment.RootId);
            Assert.Equal(0, comment.Depth);
            Assert.False(string.IsNullOrWhiteSpace(comment.RawText));
            Assert.False(string.IsNullOrWhiteSpace(comment.SanitizedHtml));
        });

        _cacheMock.Verify(x => x.UpdateVersion(), Times.Once);
        _searchServiceMock.Verify(x => x.IndexAsync(
            It.IsAny<Guid>(),
            null,
            null,
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<DateTime>(),
            It.IsAny<CancellationToken>()), Times.Exactly(25));
    }

    [Fact]
    public async Task DeleteAllAsync_DeletesCommentsFilesCacheAndSearchIndex()
    {
        _repositoryMock
            .Setup(x => x.DeleteAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { "a.png", "b.txt" });

        var service = CreateService();

        await service.DeleteAllAsync();

        _repositoryMock.Verify(x => x.DeleteAllAsync(It.IsAny<CancellationToken>()), Times.Once);
        _storageMock.Verify(x => x.DeleteIfExistsAsync("a.png", It.IsAny<CancellationToken>()), Times.Once);
        _storageMock.Verify(x => x.DeleteIfExistsAsync("b.txt", It.IsAny<CancellationToken>()), Times.Once);
        _cacheMock.Verify(x => x.UpdateVersion(), Times.Once);
        _searchServiceMock.Verify(x => x.DeleteAllAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private CommentService CreateService() =>
        new(
            _repositoryMock.Object,
            _captchaMock.Object,
            new XhtmlCommentValidator(),
            new ImageAttachmentProcessor(),
            new TextAttachmentProcessor(),
            _storageMock.Object,
            _cacheMock.Object,
            _eventPublisherMock.Object,
            _searchServiceMock.Object);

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
}
