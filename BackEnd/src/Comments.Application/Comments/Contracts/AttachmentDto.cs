using Comments.Domain.Enums;

namespace Comments.Application.Comments.Contracts;

public class AttachmentDto
{
    public Guid Id { get; set; }
    public AttachmentType Type { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public string Url { get; set; } = string.Empty;
}
