namespace Comments.Application.Comments.Contracts;

public class CommentDto
{
    public Guid Id { get; set; }
    public Guid? ParentId { get; set; }
    public Guid? RootId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? HomePage { get; set; }
    public string SanitizedHtml { get; set; } = string.Empty;
    public int Depth { get; set; }
    public DateTime CreatedAt { get; set; }
    public AttachmentDto? Attachment { get; set; }
    public IReadOnlyList<CommentDto> Replies { get; set; } = Array.Empty<CommentDto>();
}
