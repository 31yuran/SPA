namespace Comments.Application.Attachments;

public interface ITextAttachmentProcessor
{
    Task<ProcessedTextResult> ValidateAndProcessAsync(
        Stream fileStream,
        string fileName,
        long fileSize,
        CancellationToken cancellationToken = default);
}
