using Comments.Application.Attachments;
using Comments.Domain.Entities;

namespace Comments.Infrastructure.Attachments;

public class TextAttachmentProcessor : ITextAttachmentProcessor
{
    public async Task<ProcessedTextResult> ValidateAndProcessAsync(
        Stream fileStream,
        string fileName,
        long fileSize,
        CancellationToken cancellationToken = default)
    {
        if (!string.Equals(Path.GetExtension(fileName), ".txt", StringComparison.OrdinalIgnoreCase))
        {
            return ProcessedTextResult.Failure("Only .txt text files are allowed.");
        }

        if (fileSize <= 0 || fileSize > Attachment.MaxTextSizeBytes)
        {
            return ProcessedTextResult.Failure(
                $"Text file size must be between 1 byte and {Attachment.MaxTextSizeBytes / 1024} KB.");
        }

        await using var buffer = new MemoryStream();
        await fileStream.CopyToAsync(buffer, cancellationToken);

        if (buffer.Length == 0 || buffer.Length > Attachment.MaxTextSizeBytes)
        {
            return ProcessedTextResult.Failure(
                $"Text file size must be between 1 byte and {Attachment.MaxTextSizeBytes / 1024} KB.");
        }

        return ProcessedTextResult.Success(buffer.ToArray());
    }
}
