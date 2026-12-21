namespace Comments.Application.Comments.Contracts;

public class PreviewCommentResult
{
    public bool IsValid { get; set; }
    public string? SanitizedHtml { get; set; }
    public IReadOnlyList<string> Errors { get; set; } = Array.Empty<string>();
}

public class AttachmentDownloadDto
{
    public Guid Id { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
}

public class AttachmentDownloadResult
{
    public AttachmentDownloadDto Metadata { get; set; } = new();
    public Stream Content { get; set; } = Stream.Null;
}
