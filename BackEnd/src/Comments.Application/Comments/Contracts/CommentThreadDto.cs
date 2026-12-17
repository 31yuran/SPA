namespace Comments.Application.Comments.Contracts;

public record CommentThreadDto(
    Guid Id,
    Guid? ParentId,
    Guid? RootId,
    string UserName,
    string Email,
    string? HomePage,
    string SanitizedHtml,
    int Depth,
    DateTime CreatedAt,
    AttachmentDto? Attachment,
    IReadOnlyList<CommentThreadDto> Replies);
