namespace Comments.Application.Comments.Contracts;

public record UploadedAttachmentInput(
    Stream ContentStream,
    string FileName,
    string ContentType,
    long SizeBytes);

public record CreateCommentCommand(
    string UserName,
    string Email,
    string? HomePage,
    Guid CaptchaId,
    string CaptchaCode,
    string Text,
    Guid? ParentId,
    string IpAddress,
    string UserAgent,
    UploadedAttachmentInput? Attachment);
