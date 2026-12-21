namespace Comments.Infrastructure.Attachments;

/// <summary>
/// Configuration options for attachment storage.
/// </summary>
public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public string UploadsPath { get; set; } = "uploads";
    public string? BlobConnectionString { get; set; }
    public string BlobContainerName { get; set; } = "attachments";
}
