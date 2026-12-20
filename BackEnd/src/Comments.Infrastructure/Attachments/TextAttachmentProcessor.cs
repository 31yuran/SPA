using System.Text;
using Comments.Application.Attachments;
using Comments.Domain.Entities;

namespace Comments.Infrastructure.Attachments;

public class TextAttachmentProcessor : ITextAttachmentProcessor
{
    private static readonly UTF8Encoding StrictUtf8 = new(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);

    public async Task<ProcessedTextResult> ValidateAndProcessAsync(
        Stream fileStream,
        string fileName,
        long fileSize,
        CancellationToken cancellationToken = default)
    {
        if (fileStream is null || !fileStream.CanRead)
        {
            return ProcessedTextResult.Failure("Text file stream is missing or unreadable.");
        }

        if (!string.Equals(Path.GetExtension(fileName), ".txt", StringComparison.OrdinalIgnoreCase))
        {
            return ProcessedTextResult.Failure("Only .txt text files are allowed.");
        }

        if (fileSize <= 0 || fileSize > Attachment.MaxTextSizeBytes)
        {
            return ProcessedTextResult.Failure(
                $"Text file size must be between 1 byte and {Attachment.MaxTextSizeBytes / 1024} KB.");
        }

        await using var inputBuffer = await AttachmentStreamReader.ReadBoundedAsync(
            fileStream,
            Attachment.MaxTextSizeBytes,
            cancellationToken);

        if (inputBuffer is null)
        {
            return ProcessedTextResult.Failure(
                $"Text file exceeds the maximum allowed size of {Attachment.MaxTextSizeBytes / 1024} KB.");
        }

        if (inputBuffer.Length == 0)
        {
            return ProcessedTextResult.Failure("Text file is empty.");
        }

        inputBuffer.Position = 0;
        string decodedText;
        try
        {
            using var reader = new StreamReader(
                inputBuffer,
                StrictUtf8,
                detectEncodingFromByteOrderMarks: true,
                leaveOpen: true);
            decodedText = await reader.ReadToEndAsync(cancellationToken);

            if (reader.CurrentEncoding.CodePage != StrictUtf8.CodePage)
            {
                return ProcessedTextResult.Failure("Text file must be valid UTF-8 plain text.");
            }
        }
        catch (DecoderFallbackException)
        {
            return ProcessedTextResult.Failure("Text file must be valid UTF-8 plain text.");
        }

        if (decodedText.Length == 0)
        {
            return ProcessedTextResult.Failure("Text file is empty.");
        }

        if (ContainsDisallowedControlCharacters(decodedText))
        {
            return ProcessedTextResult.Failure("Text file contains binary or disallowed control characters.");
        }

        return ProcessedTextResult.Success(StrictUtf8.GetBytes(decodedText));
    }

    private static bool ContainsDisallowedControlCharacters(string text)
    {
        foreach (var ch in text)
        {
            if (ch == '\x7F' || (ch < ' ' && ch is not ('\r' or '\n' or '\t')))
            {
                return true;
            }
        }

        return false;
    }
}
