namespace Comments.Application.Comments.Contracts;

public class CommentSearchHitDto
{
    public Guid CommentId { get; set; }
    public Guid? ParentId { get; set; }
    public Guid? RootId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string HighlightedText { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
