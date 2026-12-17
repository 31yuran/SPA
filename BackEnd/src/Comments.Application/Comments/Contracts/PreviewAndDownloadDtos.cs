namespace Comments.Application.Comments.Contracts;

public record PreviewCommentResult(
    bool IsValid,
    string? SanitizedHtml,
    IReadOnlyList<string> Errors);

public record AttachmentDownloadDto(
    Guid Id,
    string OriginalFileName,
    string StoredFileName,
    string ContentType);
