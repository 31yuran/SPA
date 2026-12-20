using Comments.Api.GraphQL.Types;
using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Interfaces;
using Comments.Application.Comments.Services;
using Comments.Infrastructure.DB;
using Comments.Infrastructure.DB.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Comments.Api.GraphQL;

public sealed class CommentQueries
{
    public async Task<CommentsPageGraphType> GetCommentsAsync(
        [Service] CommentsDbContext dbContext,
        CommentSortField sortBy = CommentSortField.CreatedAt,
        SortDirection sortDir = SortDirection.Desc,
        int page = 1,
        int pageSize = CommentService.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        var normalizedPage = page < 1 ? 1 : page;
        var normalizedPageSize = pageSize < 1
            ? CommentService.DefaultPageSize
            : Math.Min(pageSize, CommentService.MaxPageSize);

        var rootQuery = dbContext.Comments
            .AsNoTracking()
            .Where(c => c.ParentId == null);

        var totalCount = await rootQuery.CountAsync(cancellationToken);
        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)normalizedPageSize);

        if (totalCount == 0)
        {
            return new CommentsPageGraphType
            {
                Items = Array.Empty<CommentGraphType>(),
                Page = normalizedPage,
                PageSize = normalizedPageSize,
                TotalCount = 0,
                TotalPages = 0
            };
        }

        var items = await EfCommentRepository
            .ApplySorting(rootQuery, sortBy, sortDir)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(c => new CommentGraphType
            {
                Id = c.Id,
                ParentId = c.ParentId,
                RootId = c.RootId,
                AuthorId = c.AuthorId,
                SanitizedHtml = c.SanitizedHtml,
                Depth = c.Depth,
                CreatedAt = c.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return new CommentsPageGraphType
        {
            Items = items,
            Page = normalizedPage,
            PageSize = normalizedPageSize,
            TotalCount = totalCount,
            TotalPages = totalPages
        };
    }

    public Task<CommentGraphType?> GetCommentByIdAsync(
        Guid id,
        [Service] CommentsDbContext dbContext,
        CancellationToken cancellationToken = default) =>
        dbContext.Comments
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CommentGraphType
            {
                Id = c.Id,
                ParentId = c.ParentId,
                RootId = c.RootId,
                AuthorId = c.AuthorId,
                SanitizedHtml = c.SanitizedHtml,
                Depth = c.Depth,
                CreatedAt = c.CreatedAt
            })
            .FirstOrDefaultAsync(cancellationToken);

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
