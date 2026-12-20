using Comments.Domain.Enums;

namespace Comments.Domain.Entities;

public class Attachment
{
    public const int MaxImageWidth = 320;
    public const int MaxImageHeight = 240;
    public const long MaxTextSizeBytes = 100 * 1024;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CommentId { get; set; }
    public AttachmentType AttachmentType { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Comment Comment { get; set; } = null!;
}
