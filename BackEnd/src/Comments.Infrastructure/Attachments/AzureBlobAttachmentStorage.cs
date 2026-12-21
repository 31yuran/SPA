using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Comments.Application.Attachments;

namespace Comments.Infrastructure.Attachments;

/// <summary>
/// Stores and retrieves comment attachments in an Azure Blob Storage container.
/// </summary>
public sealed class AzureBlobAttachmentStorage : IAttachmentStorage, IDisposable
{
    private readonly BlobContainerClient _containerClient;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private volatile bool _containerInitialized;

    public AzureBlobAttachmentStorage(string connectionString, string containerName = "attachments")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(containerName);

        _containerClient = new BlobServiceClient(connectionString)
            .GetBlobContainerClient(containerName.Trim());
    }

    public AzureBlobAttachmentStorage(BlobContainerClient containerClient)
    {
        ArgumentNullException.ThrowIfNull(containerClient);
        _containerClient = containerClient;
    }

    public async Task<string> SaveAsync(
        byte[] content,
        string fileExtension,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        await EnsureContainerAsync(cancellationToken);

        var safeExtension = NormalizeExtension(fileExtension);
        var storedFileName = $"{Guid.CreateVersion7():N}{safeExtension}";
        var blobClient = _containerClient.GetBlobClient(storedFileName);

        await blobClient.UploadAsync(
            BinaryData.FromBytes(content),
            overwrite: true,
            cancellationToken: cancellationToken);

        return storedFileName;
    }

    public async Task<Stream?> OpenReadAsync(
        string storedFileName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storedFileName))
        {
            return null;
        }

        await EnsureContainerAsync(cancellationToken);

        var blobClient = _containerClient.GetBlobClient(Path.GetFileName(storedFileName));

        try
        {
            return await blobClient.OpenReadAsync(
                new BlobOpenReadOptions(allowModifications: false),
                cancellationToken);
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return null;
        }
    }

    public async Task DeleteIfExistsAsync(
        string storedFileName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storedFileName))
        {
            return;
        }

        await EnsureContainerAsync(cancellationToken);

        var blobClient = _containerClient.GetBlobClient(Path.GetFileName(storedFileName));
        await blobClient.DeleteIfExistsAsync(cancellationToken: cancellationToken);
    }

    public void Dispose()
    {
        _initLock.Dispose();
    }

    private async Task EnsureContainerAsync(CancellationToken cancellationToken)
    {
        if (_containerInitialized)
        {
            return;
        }

        await _initLock.WaitAsync(cancellationToken);
        try
        {
            if (!_containerInitialized)
            {
                await _containerClient.CreateIfNotExistsAsync(
                    PublicAccessType.None,
                    cancellationToken: cancellationToken);
                _containerInitialized = true;
            }
        }
        finally
        {
            _initLock.Release();
        }
    }

    private static string NormalizeExtension(string? fileExtension)
    {
        if (string.IsNullOrWhiteSpace(fileExtension))
        {
            return string.Empty;
        }

        var trimmed = fileExtension.Trim();
        return trimmed.StartsWith('.') ? trimmed.ToLowerInvariant() : $".{trimmed.ToLowerInvariant()}";
    }
}
