using Comments.Application.Attachments;

namespace Comments.Infrastructure.Attachments;

public class LocalDiskAttachmentStorage : IAttachmentStorage
{
    private readonly string _baseDirectory;

    public LocalDiskAttachmentStorage(string uploadsDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(uploadsDirectory);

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
        var storedFileName = $"{Guid.CreateVersion7():N}{safeExtension}";
        var fullPath = ResolveSafePath(storedFileName);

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

        var fullPath = ResolveSafePath(storedFileName);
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
            var fullPath = ResolveSafePath(storedFileName);
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }

        return Task.CompletedTask;
    }

    private string ResolveSafePath(string storedFileName)
    {
        var fileNameOnly = Path.GetFileName(storedFileName);
        var combined = Path.GetFullPath(Path.Combine(_baseDirectory, fileNameOnly));
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        if (!combined.StartsWith(_baseDirectory + Path.DirectorySeparatorChar, comparison))
        {
            throw new InvalidOperationException("Invalid attachment path.");
        }

        return combined;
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
