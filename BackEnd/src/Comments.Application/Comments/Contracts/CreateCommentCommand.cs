namespace Comments.Application.Comments.Contracts;

public class UploadedAttachmentInput
{
    public Stream ContentStream { get; set; } = Stream.Null;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
}

public class CreateCommentCommand
{
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? HomePage { get; set; }
    public Guid CaptchaId { get; set; }
    public string CaptchaCode { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public Guid? ParentId { get; set; }
    public string IpAddress { get; set; } = string.Empty;
    public string UserAgent { get; set; } = string.Empty;
    public UploadedAttachmentInput? Attachment { get; set; }
}
