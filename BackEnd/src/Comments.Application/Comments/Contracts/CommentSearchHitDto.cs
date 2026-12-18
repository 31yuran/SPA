namespace Comments.Application.Comments.Contracts;

public record CommentSearchHitDto(
    Guid CommentId,
    Guid? ParentId,
    Guid? RootId,
    string UserName,
    string Email,
    string HighlightedText,
    DateTime CreatedAt);
