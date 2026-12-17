namespace Comments.Application.Attachments;

public record ProcessedImageResult(
    bool IsValid,
    byte[]? Content,
    string? ContentType,
    string? FileExtension,
    int Width,
    int Height,
    string? Error)
{
    public static ProcessedImageResult Success(
        byte[] content,
        string contentType,
        string fileExtension,
        int width,
        int height) =>
        new(true, content, contentType, fileExtension, width, height, null);

    public static ProcessedImageResult Failure(string error) =>
        new(false, null, null, null, 0, 0, error);
}
