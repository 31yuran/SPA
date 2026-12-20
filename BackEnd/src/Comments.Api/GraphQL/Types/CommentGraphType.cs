using Comments.Api.GraphQL.DataLoaders;
using Comments.Domain.Entities;

namespace Comments.Api.GraphQL.Types;

public sealed record CommentGraphType(
    Guid Id,
    Guid? ParentId,
    Guid? RootId,
    Guid AuthorId,
    string SanitizedHtml,
    int Depth,
    DateTime CreatedAt)
{
    public static CommentGraphType FromEntity(Comment comment) =>
        new(
            comment.Id,
            comment.ParentId,
            comment.RootId,
            comment.AuthorId,
            comment.SanitizedHtml,
            comment.Depth,
            comment.CreatedAt);

    public Task<AuthorGraphType?> GetAuthorAsync(
        AuthorByIdDataLoader loader,
        CancellationToken cancellationToken) =>
        loader.LoadAsync(AuthorId, cancellationToken);

    public Task<AttachmentGraphType?> GetAttachmentAsync(
        AttachmentByCommentIdDataLoader loader,
        CancellationToken cancellationToken) =>
        loader.LoadAsync(Id, cancellationToken);

    public async Task<IReadOnlyList<CommentGraphType>> GetRepliesAsync(
        RepliesByParentDataLoader loader,
        CancellationToken cancellationToken) =>
        (await loader.LoadAsync(Id, cancellationToken)) ?? Array.Empty<CommentGraphType>();
}
