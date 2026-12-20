using Comments.Application.Attachments;

namespace Comments.Infrastructure.Attachments;

public class LocalDiskAttachmentStorage : IAttachmentStorage
{
    private readonly string _baseDirectory;

    public LocalDiskAttachmentStorage(string uploadsDirectory)
    {
        var resolved = Path.IsPathRooted(uploadsDirectory)
            ? uploadsDirectory
            : Path.Combine(AppContext.BaseDirectory, uploadsDirectory);

        _baseDirectory = Path.GetFullPath(resolved);
        Directory.CreateDirectory(_baseDirectory);
    }

    public async Task<string> SaveAsync(
        byte[] content,
        string fileExtension,
        CancellationToken cancellationToken = default)
    {
        var safeExtension = NormalizeExtension(fileExtension);
        var storedFileName = $"{Guid.NewGuid():N}{safeExtension}";
        var fullPath = Path.Combine(_baseDirectory, Path.GetFileName(storedFileName));

        await File.WriteAllBytesAsync(fullPath, content, cancellationToken);
        return storedFileName;
    }

    public Task<Stream?> OpenReadAsync(
        string storedFileName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storedFileName))
        {
            return Task.FromResult<Stream?>(null);
        }

        var fullPath = Path.Combine(_baseDirectory, Path.GetFileName(storedFileName));
        if (!File.Exists(fullPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = File.OpenRead(fullPath);
        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteIfExistsAsync(
        string storedFileName,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(storedFileName))
        {
            var fullPath = Path.Combine(_baseDirectory, Path.GetFileName(storedFileName));

			if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }

        return Task.CompletedTask;
    }

    private static string NormalizeExtension(string fileExtension)
    {
        var trimmed = fileExtension.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return string.Empty;
        }

        return trimmed.StartsWith('.') ? trimmed.ToLowerInvariant() : $".{trimmed.ToLowerInvariant()}";
    }
}
