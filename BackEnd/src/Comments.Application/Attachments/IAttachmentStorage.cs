namespace Comments.Application.Attachments;

public interface IAttachmentStorage
{
    Task<string> SaveAsync(
        byte[] content,
        string fileExtension,
        CancellationToken cancellationToken = default);

    Task<Stream?> OpenReadAsync(
        string storedFileName,
        CancellationToken cancellationToken = default);

    Task DeleteIfExistsAsync(
        string storedFileName,
        CancellationToken cancellationToken = default);
}
