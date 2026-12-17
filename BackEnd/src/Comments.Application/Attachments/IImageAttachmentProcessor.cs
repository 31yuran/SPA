namespace Comments.Application.Attachments;

public interface IImageAttachmentProcessor
{
    Task<ProcessedImageResult> ValidateAndProcessAsync(
        Stream fileStream,
        string fileName,
        long fileSize,
        CancellationToken cancellationToken = default);
}
