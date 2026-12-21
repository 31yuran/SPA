using Comments.Application.Comments.Contracts;
using Comments.Domain.Entities;

namespace Comments.Application.Comments.Interfaces;

public interface ICommentRepository
{
    Task<PagedResult<CommentDto>> GetPageAsync(
        CommentSortField sortBy,
        SortDirection sortDir,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<PagedResult<CommentDto>> GetFilteredPageAsync(
        CommentFilter filter,
        CommentSortField sortBy,
        SortDirection sortDir,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<Comment?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        ClientIdentity author,
        Comment comment,
        CancellationToken cancellationToken = default);

    Task AddRangeAsync(
        IEnumerable<ClientIdentity> authors,
        IEnumerable<Comment> comments,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> DeleteAllAsync(
        CancellationToken cancellationToken = default);

    Task<AttachmentDownloadDto?> GetAttachmentByIdAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default);
}
