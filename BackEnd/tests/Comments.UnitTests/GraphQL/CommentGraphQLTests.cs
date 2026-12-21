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

    [Fact]
    public async Task FilterCommentsQuery_PassesFilterAndPagingParametersToCommentService()
    {
        var commentId = Guid.NewGuid();
        var replyId = Guid.NewGuid();
        var attachmentId = Guid.NewGuid();
        var dateFrom = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var dateTo = new DateTimeOffset(2026, 12, 20, 23, 59, 59, TimeSpan.Zero);

        var pageResult = new PagedResult<CommentDto>
        {
            Items = new[]
            {
                new CommentDto
                {
                    Id = commentId,
                    UserName = "Alice",
                    Email = "alice@example.com",
                    SanitizedHtml = "Filtered root",
                    CreatedAt = dateFrom.UtcDateTime,
                    Attachment = new AttachmentDto
                    {
                        Id = attachmentId,
                        Type = AttachmentType.Image,
                        OriginalFileName = "photo.png",
                        ContentType = "image/png",
                        SizeBytes = 2048,
                        Width = 320,
                        Height = 240,
                        Url = $"/api/attachments/{attachmentId}"
                    },
                    Replies = new[]
                    {
                        new CommentDto
                        {
                            Id = replyId,
                            ParentId = commentId,
                            RootId = commentId,
                            UserName = "Bob",
                            Email = "bob@example.com",
                            SanitizedHtml = "Reply inside filtered thread",
                            Depth = 1,
                            CreatedAt = dateTo.UtcDateTime
                        }
                    }
                }
            },
            Page = 1,
            PageSize = 10,
            TotalCount = 1,
            TotalPages = 1
        };

        CommentFilter? capturedFilter = null;
        var commentServiceMock = new Mock<ICommentService>();
        commentServiceMock
            .Setup(x => x.FilterCommentsAsync(
                It.IsAny<CommentFilter>(),
                CommentSortField.UserName,
                SortDirection.Asc,
                1,
                10,
                It.IsAny<CancellationToken>()))
            .Callback<CommentFilter, CommentSortField, SortDirection, int, int, CancellationToken>(
                (filter, _, _, _, _, _) => capturedFilter = filter)
            .ReturnsAsync(pageResult);

        await using var provider = BuildGraphQLServiceProvider(commentServiceMock.Object);
        var executor = await provider.GetRequestExecutorAsync();

        var request = OperationRequestBuilder.New()
            .SetDocument("""
                query FilterComments(
                  $userName: String
                  $email: String
                  $dateFrom: DateTime
                  $dateTo: DateTime
                  $sortBy: CommentSortField!
                  $sortDir: SortDirection!
                  $page: Int!
                  $pageSize: Int!
                ) {
                  filterComments(
                    userName: $userName
                    email: $email
                    dateFrom: $dateFrom
                    dateTo: $dateTo
                    sortBy: $sortBy
                    sortDir: $sortDir
                    page: $page
                    pageSize: $pageSize
                  ) {
                    page
                    pageSize
                    totalCount
                    totalPages
                    items {
                      id
                      parentId
                      rootId
                      userName
                      email
                      homePage
                      sanitizedHtml
                      depth
                      createdAt
                      attachment {
                        id
                        type
                        originalFileName
                        contentType
                        sizeBytes
                        width
                        height
                        url
                      }
                      replies {
                        id
                        parentId
                        rootId
                        userName
                        email
                        homePage
                        sanitizedHtml
                        depth
                        createdAt
                        attachment {
                          id
                          type
                          originalFileName
                          contentType
                          sizeBytes
                          width
                          height
                          url
                        }
                      }
                    }
                  }
                }
                """)
            .SetVariableValues(new Dictionary<string, object?>
            {
                ["userName"] = "Alice",
                ["email"] = "alice@",
                ["dateFrom"] = dateFrom.ToString("O"),
                ["dateTo"] = dateTo.ToString("O"),
                ["sortBy"] = "USER_NAME",
                ["sortDir"] = "ASC",
                ["page"] = 1,
                ["pageSize"] = 10
            })
            .Build();

        var result = await executor.ExecuteAsync(request);
        var operationResult = result.ExpectOperationResult();
        Assert.True(
            operationResult.Errors is null || operationResult.Errors.Count == 0,
            string.Join("; ", operationResult.Errors?.Select(e => e.Message) ?? Array.Empty<string>()));

        Assert.NotNull(capturedFilter);
        Assert.Equal("Alice", capturedFilter.UserName);
        Assert.Equal("alice@", capturedFilter.Email);
        Assert.Equal(dateFrom, capturedFilter.DateFrom);
        Assert.Equal(dateTo, capturedFilter.DateTo);

        var json = operationResult.ToJson();
        Assert.Contains($"\"{commentId:D}\"", json);
        Assert.Contains($"\"{replyId:D}\"", json);
        Assert.Contains("\"photo.png\"", json);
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
