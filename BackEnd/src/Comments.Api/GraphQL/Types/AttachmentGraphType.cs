using Comments.Domain.Enums;

namespace Comments.Api.GraphQL.Types;

public class AttachmentGraphType
{
    public Guid Id { get; set; }
    public AttachmentType AttachmentType { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public string DownloadUrl { get; set; } = string.Empty;
}
