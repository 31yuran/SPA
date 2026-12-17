using Comments.Application.Comments.Contracts;

namespace Comments.Application.Comments.Services;

public interface ICommentService
{
    Task<PagedResult<CommentThreadDto>> GetCommentsAsync(
        CommentSortField sortBy,
        SortDirection sortDir,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    PreviewCommentResult Preview(string rawText);

    Task<CreateCommentResult> CreateAsync(
        CreateCommentCommand command,
        CancellationToken cancellationToken = default);

    Task<(AttachmentDownloadDto Metadata, Stream Content)?> GetAttachmentForDownloadAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default);
}
