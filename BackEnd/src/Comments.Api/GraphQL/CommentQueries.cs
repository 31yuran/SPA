using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Interfaces;
using Comments.Application.Comments.Services;

namespace Comments.Api.GraphQL;

public class CommentQueries
{
    public Task<PagedResult<CommentDto>> GetCommentsAsync([Service] ICommentService commentService,
        CommentSortField sortBy = CommentSortField.CreatedAt, SortDirection sortDir = SortDirection.Desc,
        int page = 1, int pageSize = CommentService.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
       return commentService.GetCommentsAsync(sortBy, sortDir, page, pageSize, cancellationToken);
    }

    public Task<PagedResult<CommentDto>> FilterCommentsAsync(
        [Service] ICommentService commentService,
        string? userName = null,
        string? email = null,
        DateTimeOffset? dateFrom = null,
        DateTimeOffset? dateTo = null,
        CommentSortField sortBy = CommentSortField.CreatedAt,
        SortDirection sortDir = SortDirection.Desc,
        int page = 1,
        int pageSize = CommentService.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        var filter = new CommentFilter
        {
            UserName = userName,
            Email = email,
            DateFrom = dateFrom,
            DateTo = dateTo
        };

        return commentService.FilterCommentsAsync(
            filter,
            sortBy,
            sortDir,
            page,
            pageSize,
            cancellationToken);
    }

    public async Task<IReadOnlyList<CommentSearchHitDto>> SearchCommentsAsync(
        string query,
        [Service] ICommentSearchService searchService,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<CommentSearchHitDto>();
        }

        return await searchService.SearchAsync(
            query.Trim(),
            Math.Clamp(limit, 1, 50),
            cancellationToken);
    }
}
