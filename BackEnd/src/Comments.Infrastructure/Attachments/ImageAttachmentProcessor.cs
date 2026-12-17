using Comments.Application.Attachments;
using Comments.Domain.Entities;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Processing;

namespace Comments.Infrastructure.Attachments;

public class ImageAttachmentProcessor : IImageAttachmentProcessor
{
    public const long MaxUploadBytes = 5 * 1024 * 1024;
    public const int MaxSourceDimension = 8192;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".gif"
    };

    private record ImageFormatSpec(
        string ContentType,
        string Extension,
        IImageEncoder Encoder);

    private static readonly ImageFormatSpec JpegSpec = new("image/jpeg", ".jpg", new JpegEncoder { Quality = 85 });
    private static readonly ImageFormatSpec PngSpec = new("image/png", ".png", new PngEncoder());
    private static readonly ImageFormatSpec GifSpec = new("image/gif", ".gif", new GifEncoder());

    public async Task<ProcessedImageResult> ValidateAndProcessAsync(
        Stream fileStream,
        string fileName,
        long fileSize,
        CancellationToken cancellationToken = default)
    {
        if (fileStream is null || !fileStream.CanRead)
        {
            return ProcessedImageResult.Failure("Image stream is missing or unreadable.");
        }

        if (fileSize <= 0 || fileSize > MaxUploadBytes)
        {
            return ProcessedImageResult.Failure(
                $"Image file size must be between 1 byte and {MaxUploadBytes / (1024 * 1024)} MB.");
        }

        var extension = Path.GetExtension(fileName);
        if (!string.IsNullOrEmpty(extension) && !AllowedExtensions.Contains(extension))
        {
            return ProcessedImageResult.Failure("Only JPG, PNG, and GIF image files are allowed.");
        }

        await using var inputBuffer = await ReadBoundedAsync(fileStream, cancellationToken);
        if (inputBuffer is null)
        {
            return ProcessedImageResult.Failure(
                $"Image exceeds the maximum allowed size of {MaxUploadBytes / (1024 * 1024)} MB.");
        }

        if (inputBuffer.Length == 0)
        {
            return ProcessedImageResult.Failure("Image file is empty.");
        }

        try
        {
            inputBuffer.Position = 0;
            var info = await Image.IdentifyAsync(inputBuffer, cancellationToken);
            var spec = ResolveFormatSpec(info.Metadata.DecodedImageFormat);
            if (spec is null)
            {
                return ProcessedImageResult.Failure("Only JPG, PNG, and GIF images are allowed.");
            }

            if (info.Width <= 0 || info.Height <= 0 ||
                info.Width > MaxSourceDimension || info.Height > MaxSourceDimension)
            {
                return ProcessedImageResult.Failure(
                    $"Image dimensions must be within {MaxSourceDimension}x{MaxSourceDimension} pixels.");
            }

            inputBuffer.Position = 0;
            using var image = await Image.LoadAsync(inputBuffer, cancellationToken);

            if (image.Width > Attachment.MaxImageWidth || image.Height > Attachment.MaxImageHeight)
            {
                image.Mutate(ctx => ctx.Resize(new ResizeOptions
                {
                    Size = new Size(Attachment.MaxImageWidth, Attachment.MaxImageHeight),
                    Mode = ResizeMode.Max
                }));
            }

            image.Metadata.ExifProfile = null;
            image.Metadata.IptcProfile = null;
            image.Metadata.XmpProfile = null;

            await using var outputBuffer = new MemoryStream();
            await image.SaveAsync(outputBuffer, spec.Encoder, cancellationToken);

            return ProcessedImageResult.Success(
                outputBuffer.ToArray(),
                spec.ContentType,
                spec.Extension,
                image.Width,
                image.Height);
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException)
        {
            return ProcessedImageResult.Failure("Invalid or corrupted image file.");
        }
    }

    private static ImageFormatSpec? ResolveFormatSpec(IImageFormat? format) => format switch
    {
        JpegFormat => JpegSpec,
        PngFormat => PngSpec,
        GifFormat => GifSpec,
        _ => null
    };

    private static async Task<MemoryStream?> ReadBoundedAsync(
        Stream source,
        CancellationToken cancellationToken)
    {
        var memoryStream = new MemoryStream();
        var buffer = new byte[81920];
        long totalRead = 0;

        int bytesRead;
        while ((bytesRead = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
            totalRead += bytesRead;
            if (totalRead > MaxUploadBytes)
            {
                await memoryStream.DisposeAsync();
                return null;
            }

            await memoryStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
        }

        return memoryStream;
    }
}
