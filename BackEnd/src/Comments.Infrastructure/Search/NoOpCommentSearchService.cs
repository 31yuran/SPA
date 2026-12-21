using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Interfaces;

namespace Comments.Infrastructure.Search;

public class NoOpCommentSearchService : ICommentSearchService
{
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
        Task.FromResult<IReadOnlyList<CommentSearchHitDto>>(Array.Empty<CommentSearchHitDto>());

    public Task DeleteAllAsync(CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}