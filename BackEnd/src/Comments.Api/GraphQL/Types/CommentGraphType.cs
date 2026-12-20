using Comments.Api.GraphQL.DataLoaders;
using Comments.Domain.Entities;

namespace Comments.Api.GraphQL.Types;

public class CommentGraphType
{
    public Guid Id { get; set; }
    public Guid? ParentId { get; set; }
    public Guid? RootId { get; set; }
    public Guid AuthorId { get; set; }
    public string SanitizedHtml { get; set; } = string.Empty;
    public int Depth { get; set; }
    public DateTime CreatedAt { get; set; }

    public static CommentGraphType FromEntity(Comment comment) =>
        new()
        {
            Id = comment.Id,
            ParentId = comment.ParentId,
            RootId = comment.RootId,
            AuthorId = comment.AuthorId,
            SanitizedHtml = comment.SanitizedHtml,
            Depth = comment.Depth,
            CreatedAt = comment.CreatedAt
        };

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
