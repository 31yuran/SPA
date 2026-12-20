using Comments.Api.GraphQL;
using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Interfaces;
using Comments.Application.Comments.Services;
using Comments.Domain.Enums;
using HotChocolate;
using HotChocolate.Execution;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace Comments.UnitTests.GraphQL;

public class CommentGraphQLTests
{
    [Fact]
    public async Task CommentsQuery_ReturnsPagedRootsWithAttachmentAndReplies_ViaCommentService()
    {
        var rootId = Guid.NewGuid();
        var replyId = Guid.NewGuid();
        var attachmentId = Guid.NewGuid();

        var pageResult = new PagedResult<CommentDto>
        {
            Items = new[]
            {
                new CommentDto
                {
                    Id = rootId,
                    UserName = "Alice",
                    Email = "alice@example.com",
                    SanitizedHtml = "Root text",
                    Attachment = new AttachmentDto
                    {
                        Id = attachmentId,
                        Type = AttachmentType.Text,
                        OriginalFileName = "note.txt",
                        ContentType = "text/plain",
                        SizeBytes = 128,
                        Url = $"/api/attachments/{attachmentId}"
                    },
                    Replies = new[]
                    {
                        new CommentDto
                        {
                            Id = replyId,
                            ParentId = rootId,
                            RootId = rootId,
                            UserName = "Alice",
                            SanitizedHtml = "Reply text",
                            Depth = 1
                        }
                    }
                }
            },
            Page = 1,
            PageSize = 25,
            TotalCount = 1,
            TotalPages = 1
        };

        var commentServiceMock = new Mock<ICommentService>();
        commentServiceMock
            .Setup(x => x.GetCommentsAsync(
                CommentSortField.CreatedAt, SortDirection.Desc, 1, 25, It.IsAny<CancellationToken>()))
            .ReturnsAsync(pageResult);

        await using var provider = BuildGraphQLServiceProvider(commentServiceMock.Object);
        var executor = await provider.GetRequestExecutorAsync();

        var result = await executor.ExecuteAsync("""
            {
              comments(page: 1, pageSize: 25) {
                totalCount
                items {
                  id
                  userName
                  sanitizedHtml
                  attachment {
                    originalFileName
                    url
                  }
                  replies {
                    id
                    userName
                    sanitizedHtml
                  }
                }
              }
            }
            """);

        var operationResult = result.ExpectOperationResult();
        Assert.True(operationResult.Errors is null || operationResult.Errors.Count == 0);

        var json = operationResult.ToJson();
        Assert.Contains($"\"{rootId:D}\"", json);
        Assert.Contains("\"userName\": \"Alice\"", json);
        Assert.Contains("\"originalFileName\": \"note.txt\"", json);
        Assert.Contains($"/api/attachments/{attachmentId}", json);
        Assert.Contains($"\"{replyId:D}\"", json);
        Assert.Contains("Reply text", json);
    }

    [Fact]
    public async Task CommentsQuery_RejectsQueriesExceedingMaxExecutionDepth()
    {
        await using var provider = BuildGraphQLServiceProvider();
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

        var operationResult = result.ExpectOperationResult();
        Assert.NotNull(operationResult.Errors);
        Assert.NotEmpty(operationResult.Errors);
    }

    [Fact]
    public async Task SearchCommentsQuery_DelegatesToSearchService()
    {
        var hitId = Guid.NewGuid();
        var searchServiceMock = new Mock<ICommentSearchService>();
        searchServiceMock
            .Setup(x => x.SearchAsync("GraphQL", 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new CommentSearchHitDto
                {
                    CommentId = hitId,
                    UserName = "Bob",
                    Email = "bob@example.com",
                    HighlightedText = "Found <mark>GraphQL</mark>",
                    CreatedAt = DateTime.UtcNow
                }
            });

        await using var provider = BuildGraphQLServiceProvider(searchService: searchServiceMock.Object);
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

        var operationResult = result.ExpectOperationResult();
        Assert.True(operationResult.Errors is null || operationResult.Errors.Count == 0);

        var json = operationResult.ToJson();
        Assert.Contains($"\"{hitId:D}\"", json);
        Assert.Contains("\"userName\": \"Bob\"", json);
        Assert.Contains("Found <mark>GraphQL</mark>", json);
    }

    [Fact]
    public async Task PreviewCommentMutation_ValidatesAndSanitizesHtml()
    {
        var commentServiceMock = new Mock<ICommentService>();
        commentServiceMock
            .Setup(x => x.Preview(It.IsAny<string>()))
            .Returns(new PreviewCommentResult
            {
                IsValid = false,
                Errors = new[] { "HTML tag '<script>' is not allowed." }
            });

        await using var provider = BuildGraphQLServiceProvider(commentServiceMock.Object);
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

        var operationResult = result.ExpectOperationResult();
        Assert.True(operationResult.Errors is null || operationResult.Errors.Count == 0);

        var json = operationResult.ToJson();
        Assert.Contains("\"isValid\": false", json);
        Assert.Contains("HTML tag", json);
    }

    private static ServiceProvider BuildGraphQLServiceProvider(
        ICommentService? commentService = null,
        ICommentSearchService? searchService = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(searchService ?? Mock.Of<ICommentSearchService>());
        services.AddScoped(_ => commentService ?? Mock.Of<ICommentService>());
        services.AddCommentsGraphQL();

        return services.BuildServiceProvider();
    }
}
