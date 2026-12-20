using System.Text.Json;
using Comments.Api.GraphQL;
using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Interfaces;
using Comments.Application.Comments.Services;
using Comments.Application.Security;
using Comments.Domain.Entities;
using Comments.Domain.Enums;
using Comments.Infrastructure.DB;
using HotChocolate;
using HotChocolate.Execution;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Comments.UnitTests.GraphQL;

public class CommentGraphQLTests
{
    [Fact]
    public async Task CommentsQuery_ReturnsPagedRootsWithAuthorAttachmentAndReplies_ViaDataLoaders()
    {
        var dbName = $"gql-test-{Guid.NewGuid()}";
        var author = new ClientIdentity
        {
            UserName = "Alice",
            Email = "alice@example.com",
            HomePage = "https://example.com",
            IpAddress = "127.0.0.1",
            UserAgent = "TestAgent"
        };
        var root = new Comment
        {
            AuthorId = author.Id,
            RawText = "Root text",
            SanitizedHtml = "Root text",
            Depth = 0
        };
        var attachment = new Attachment
        {
            CommentId = root.Id,
            AttachmentType = AttachmentType.Text,
            OriginalFileName = "note.txt",
            StoredFileName = "stored.txt",
            ContentType = "text/plain",
            SizeBytes = 128
        };
        var reply = new Comment
        {
            AuthorId = author.Id,
            ParentId = root.Id,
            RootId = root.Id,
            RawText = "Reply text",
            SanitizedHtml = "Reply text",
            Depth = 1
        };

        await using var provider = BuildGraphQLServiceProvider(dbName);
        await using (var seedScope = provider.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<CommentsDbContext>();
            db.ClientIdentities.Add(author);
            db.Comments.AddRange(root, reply);
            db.Attachments.Add(attachment);
            await db.SaveChangesAsync();
        }

        var executor = await provider.GetRequestExecutorAsync();
        var result = await executor.ExecuteAsync("""
            {
              comments(page: 1, pageSize: 25) {
                totalCount
                items {
                  id
                  sanitizedHtml
                  author {
                    userName
                    email
                  }
                  attachment {
                    originalFileName
                    downloadUrl
                  }
                  replies {
                    id
                    sanitizedHtml
                    author {
                      userName
                    }
                  }
                }
              }
            }
            """);

        using var json = ParseExecutionResult(result);
        Assert.False(json.RootElement.TryGetProperty("errors", out _));

        var comments = json.RootElement.GetProperty("data").GetProperty("comments");
        Assert.Equal(1, comments.GetProperty("totalCount").GetInt32());

        var firstItem = comments.GetProperty("items")[0];
        Assert.Equal(root.Id.ToString("D"), firstItem.GetProperty("id").GetString());
        Assert.Equal("Alice", firstItem.GetProperty("author").GetProperty("userName").GetString());
        Assert.Equal("note.txt", firstItem.GetProperty("attachment").GetProperty("originalFileName").GetString());
        Assert.Equal($"/api/attachments/{attachment.Id}", firstItem.GetProperty("attachment").GetProperty("downloadUrl").GetString());

        var firstReply = firstItem.GetProperty("replies")[0];
        Assert.Equal(reply.Id.ToString("D"), firstReply.GetProperty("id").GetString());
        Assert.Equal("Reply text", firstReply.GetProperty("sanitizedHtml").GetString());
        Assert.Equal("Alice", firstReply.GetProperty("author").GetProperty("userName").GetString());
    }

    [Fact]
    public async Task CommentsQuery_RejectsQueriesExceedingMaxExecutionDepth()
    {
        await using var provider = BuildGraphQLServiceProvider($"gql-depth-{Guid.NewGuid()}");
        var executor = await provider.GetRequestExecutorAsync();

        var result = await executor.ExecuteAsync("""
            {
              comments {
                items {
                  replies {
                    replies {
                      replies {
                        replies {
                          id
                        }
                      }
                    }
                  }
                }
              }
            }
            """);

        using var json = ParseExecutionResult(result);
        Assert.True(json.RootElement.TryGetProperty("errors", out var errors));
        Assert.True(errors.GetArrayLength() > 0);
    }

    [Fact]
    public async Task SearchCommentsQuery_DelegatesToSearchService()
    {
        var hitId = Guid.NewGuid();
        var searchService = new StubCommentSearchService(new[]
        {
            new CommentSearchHitDto
            {
                CommentId = hitId,
                ParentId = null,
                RootId = null,
                UserName = "Bob",
                Email = "bob@example.com",
                HighlightedText = "Found <mark>GraphQL</mark>",
                CreatedAt = DateTime.UtcNow
            }
        });

        await using var provider = BuildGraphQLServiceProvider($"gql-search-{Guid.NewGuid()}", searchService);
        var executor = await provider.GetRequestExecutorAsync();

        var result = await executor.ExecuteAsync("""
            {
              searchComments(query: "GraphQL") {
                commentId
                userName
                highlightedText
              }
            }
            """);

        using var json = ParseExecutionResult(result);
        Assert.False(json.RootElement.TryGetProperty("errors", out _));

        var hit = json.RootElement.GetProperty("data").GetProperty("searchComments")[0];
        Assert.Equal(hitId.ToString("D"), hit.GetProperty("commentId").GetString());
        Assert.Equal("Bob", hit.GetProperty("userName").GetString());
        Assert.Equal("Found <mark>GraphQL</mark>", hit.GetProperty("highlightedText").GetString());
    }

    [Fact]
    public async Task PreviewCommentMutation_ValidatesAndSanitizesHtml()
    {
        await using var provider = BuildGraphQLServiceProvider($"gql-preview-{Guid.NewGuid()}");
        var executor = await provider.GetRequestExecutorAsync();

        var result = await executor.ExecuteAsync("""
            mutation {
              previewComment(text: "<strong>Hello</strong> <script>alert(1)</script>") {
                isValid
                sanitizedHtml
                errors
              }
            }
            """);

        using var json = ParseExecutionResult(result);
        Assert.False(json.RootElement.TryGetProperty("errors", out _));

        var payload = json.RootElement.GetProperty("data").GetProperty("previewComment");
        Assert.False(payload.GetProperty("isValid").GetBoolean());
        Assert.True(payload.GetProperty("errors").GetArrayLength() > 0);
    }

    private static JsonDocument ParseExecutionResult(IExecutionResult result)
    {
        var operationResult = result.ExpectOperationResult();
        return JsonDocument.Parse(operationResult.ToJson());
    }

    private static ServiceProvider BuildGraphQLServiceProvider(
        string databaseName,
        ICommentSearchService? searchService = null)
    {
        var services = new ServiceCollection();
        services.AddDbContext<CommentsDbContext>(options =>
            options.UseInMemoryDatabase(databaseName));
        services.AddSingleton<ICommentSearchService>(searchService ?? new StubCommentSearchService(Array.Empty<CommentSearchHitDto>()));
        services.AddSingleton<IXhtmlCommentValidator, XhtmlCommentValidator>();
        services.AddScoped<ICommentService, PreviewOnlyCommentService>();
        services.AddCommentsGraphQL();

        return services.BuildServiceProvider();
    }

    private sealed class StubCommentSearchService : ICommentSearchService
    {
        private readonly IReadOnlyList<CommentSearchHitDto> _hits;

        public StubCommentSearchService(IReadOnlyList<CommentSearchHitDto> hits)
        {
            _hits = hits;
        }

        public Task IndexAsync(
            Guid commentId,
            Guid? parentId,
            Guid? rootId,
            string userName,
            string email,
            string sanitizedHtml,
            DateTime createdAt,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<CommentSearchHitDto>> SearchAsync(
            string query,
            int limit = 20,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_hits);
    }

    private sealed class PreviewOnlyCommentService : ICommentService
    {
        private readonly IXhtmlCommentValidator _validator;

        public PreviewOnlyCommentService(IXhtmlCommentValidator validator)
        {
            _validator = validator;
        }

        public PreviewCommentResult Preview(string rawText)
        {
            var res = _validator.ValidateAndSanitize(rawText);
            return new PreviewCommentResult
            {
                IsValid = res.IsValid,
                SanitizedHtml = res.SanitizedHtml,
                Errors = res.Errors
            };
        }

        public Task<PagedResult<CommentDto>> GetCommentsAsync(
            CommentSortField sortBy,
            SortDirection sortDir,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CreateCommentResult> CreateAsync(
            CreateCommentCommand command,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<AttachmentDownloadResult?> GetAttachmentForDownloadAsync(
            Guid attachmentId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
