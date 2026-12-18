using Comments.Domain.Enums;

namespace Comments.Domain.Entities;

public sealed class Attachment
{
    public const int MaxImageWidth = 320;
    public const int MaxImageHeight = 240;
    public const long MaxTextSizeBytes = 100 * 1024;

    private Attachment() { }

    public Guid Id { get; private set; }
    public Guid CommentId { get; private set; }
    public AttachmentType AttachmentType { get; private set; }
    public string OriginalFileName { get; private set; } = null!;
    public string StoredFileName { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public long SizeBytes { get; private set; }
    public int? Width { get; private set; }
    public int? Height { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public Comment Comment { get; private set; } = null!;

    public static Attachment CreateImage(
        Guid commentId,
        string originalFileName,
        string storedFileName,
        string contentType,
        long sizeBytes,
        int width,
        int height,
        DateTime? createdAt = null)
    {
        ValidateCommon(commentId, originalFileName, storedFileName, contentType, sizeBytes);

        if (width <= 0 || width > MaxImageWidth)
        {
            throw new ArgumentOutOfRangeException(nameof(width), $"Image width must be between 1 and {MaxImageWidth}.");
        }

        if (height <= 0 || height > MaxImageHeight)
        {
            throw new ArgumentOutOfRangeException(nameof(height), $"Image height must be between 1 and {MaxImageHeight}.");
        }

        return new Attachment
        {
            Id = Guid.CreateVersion7(),
            CommentId = commentId,
            AttachmentType = AttachmentType.Image,
            OriginalFileName = originalFileName.Trim(),
            StoredFileName = storedFileName.Trim(),
            ContentType = contentType.Trim(),
            SizeBytes = sizeBytes,
            Width = width,
            Height = height,
            CreatedAt = createdAt ?? DateTime.UtcNow
        };
    }

    public static Attachment CreateText(
        Guid commentId,
        string originalFileName,
        string storedFileName,
        string contentType,
        long sizeBytes,
        DateTime? createdAt = null)
    {
        ValidateCommon(commentId, originalFileName, storedFileName, contentType, sizeBytes);

        if (sizeBytes > MaxTextSizeBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(sizeBytes), $"Text file cannot exceed {MaxTextSizeBytes} bytes.");
        }

        return new Attachment
        {
            Id = Guid.CreateVersion7(),
            CommentId = commentId,
            AttachmentType = AttachmentType.Text,
            OriginalFileName = originalFileName.Trim(),
            StoredFileName = storedFileName.Trim(),
            ContentType = contentType.Trim(),
            SizeBytes = sizeBytes,
            Width = null,
            Height = null,
            CreatedAt = createdAt ?? DateTime.UtcNow
        };
    }

    private static void ValidateCommon(
        Guid commentId,
        string originalFileName,
        string storedFileName,
        string contentType,
        long sizeBytes)
    {
        if (commentId == Guid.Empty)
        {
            throw new ArgumentException("CommentId cannot be empty.", nameof(commentId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(storedFileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        if (sizeBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sizeBytes), "File size must be positive.");
        }
    }
}
