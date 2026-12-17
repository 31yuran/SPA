namespace Comments.Application.Attachments;

public record ProcessedTextResult(
    bool IsValid,
    byte[]? Content,
    string? ContentType,
    string? FileExtension,
    string? Error)
{
    public static ProcessedTextResult Success(byte[] content) =>
        new(true, content, "text/plain; charset=utf-8", ".txt", null);

    public static ProcessedTextResult Failure(string error) =>
        new(false, null, null, null, error);
}
