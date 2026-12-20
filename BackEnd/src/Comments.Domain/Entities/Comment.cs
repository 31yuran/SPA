namespace Comments.Domain.Entities;

public class Comment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ParentId { get; set; }
    public Guid? RootId { get; set; }
    public Guid AuthorId { get; set; }
    public string RawText { get; set; } = string.Empty;
    public string SanitizedHtml { get; set; } = string.Empty;
    public int Depth { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ClientIdentity Author { get; set; } = null!;
    public Comment? Parent { get; set; }
    public Comment? Root { get; set; }
    public Attachment? Attachment { get; set; }
    public ICollection<Comment> Replies { get; set; } = new List<Comment>();
}
