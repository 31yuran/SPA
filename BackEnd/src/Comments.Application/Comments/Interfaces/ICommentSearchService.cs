using Comments.Application.Comments.Contracts;

namespace Comments.Application.Comments.Interfaces;

public interface ICommentSearchService
{
    Task IndexAsync(
        Guid commentId,
        Guid? parentId,
        Guid? rootId,
        string userName,
        string email,
        string sanitizedHtml,
        DateTime createdAt,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CommentSearchHitDto>> SearchAsync(
        string query,
        int limit = 20,
        CancellationToken cancellationToken = default);

    Task DeleteAllAsync(CancellationToken cancellationToken = default);
}