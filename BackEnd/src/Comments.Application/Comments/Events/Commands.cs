namespace Comments.Application.Comments.Events
{
    public record CommentCreatedEvent(
        Guid CommentId,
        Guid? ParentId,
        Guid? RootId,
        string AuthorUserName,
        string AuthorEmail,
        string SanitizedHtml,
        DateTime CreatedAt);
}