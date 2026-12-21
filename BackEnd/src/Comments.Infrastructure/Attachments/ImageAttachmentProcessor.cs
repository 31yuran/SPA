using Comments.Application.Attachments;
using Comments.Domain.Entities;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Processing;

namespace Comments.Infrastructure.Attachments;

public class ImageAttachmentProcessor : IImageAttachmentProcessor
{
    public async Task<ProcessedImageResult> ValidateAndProcessAsync(
        Stream fileStream,
        string fileName,
        long fileSize,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var image = await Image.LoadAsync(fileStream, cancellationToken);
            var format = image.Metadata.DecodedImageFormat;
            var (contentType, extension) = format switch
            {
                JpegFormat => ("image/jpeg", ".jpg"),
                PngFormat => ("image/png", ".png"),
                GifFormat => ("image/gif", ".gif"),
                _ => (null, null)
            };

            if (contentType is null || extension is null)
            {
                return ProcessedImageResult.Failure("Only JPG, PNG, and GIF images are allowed.");
            }

            if (image.Width > Attachment.MaxImageWidth || image.Height > Attachment.MaxImageHeight)
            {
                image.Mutate(ctx => ctx.Resize(new ResizeOptions
                {
                    Size = new Size(Attachment.MaxImageWidth, Attachment.MaxImageHeight),
                    Mode = ResizeMode.Max
                }));
            }

            await using var output = new MemoryStream();
            await image.SaveAsync(output, format!, cancellationToken);

            return ProcessedImageResult.Success(
                output.ToArray(),
                contentType,
                extension,
                image.Width,
                image.Height);
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException)
        {
            return ProcessedImageResult.Failure("Invalid or corrupted image file.");
        }
    }
}
