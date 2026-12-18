using Comments.Application.Comments.Contracts;
using Comments.Domain.Entities;

namespace Comments.Application.Comments.Interfaces;

public interface ICommentRepository
{
    Task<PagedResult<CommentThreadDto>> GetPagedThreadsAsync(
        CommentSortField sortBy,
        SortDirection sortDir,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<Comment?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<Comment?> GetByIdWithAuthorAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        ClientIdentity author,
        Comment comment,
        CancellationToken cancellationToken = default);

    Task<AttachmentDownloadDto?> GetAttachmentByIdAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default);
}
