using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Comments.Application.Attachments;
using Comments.Infrastructure;
using Comments.Infrastructure.Attachments;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace Comments.UnitTests.Attachments;

public sealed class AzureBlobAttachmentStorageTests
{
    [Fact]
    public async Task SaveAsync_CreatesPrivateContainerOnceAndUploadsNormalizedFile()
    {
        var containerMock = new Mock<BlobContainerClient>();
        var blobMock = new Mock<BlobClient>();
        string? capturedBlobName = null;
        BinaryData? capturedContent = null;

        containerMock
            .Setup(c => c.CreateIfNotExistsAsync(
                PublicAccessType.None,
                It.IsAny<IDictionary<string, string>?>(),
                It.IsAny<BlobContainerEncryptionScopeOptions?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Mock.Of<Response<BlobContainerInfo>>());

        containerMock
            .Setup(c => c.GetBlobClient(It.IsAny<string>()))
            .Callback<string>(name => capturedBlobName = name)
            .Returns(blobMock.Object);

        blobMock
            .Setup(b => b.UploadAsync(
                It.IsAny<BinaryData>(),
                true,
                It.IsAny<CancellationToken>()))
            .Callback<BinaryData, bool, CancellationToken>((data, _, _) => capturedContent = data)
            .ReturnsAsync(Mock.Of<Response<BlobContentInfo>>());

        using var storage = new AzureBlobAttachmentStorage(containerMock.Object);
        var payload = new byte[] { 1, 2, 3, 4 };

        var firstFile = await storage.SaveAsync(payload, " PNG ");
        var secondFile = await storage.SaveAsync(payload, "txt");

        Assert.EndsWith(".png", firstFile);
        Assert.EndsWith(".txt", secondFile);
        Assert.NotEqual(firstFile, secondFile);
        Assert.Equal(secondFile, capturedBlobName);
        Assert.Equal(payload, capturedContent?.ToArray());

        containerMock.Verify(c => c.CreateIfNotExistsAsync(
            PublicAccessType.None,
            It.IsAny<IDictionary<string, string>?>(),
            It.IsAny<BlobContainerEncryptionScopeOptions?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task OpenReadAsync_ReturnsNull_WhenFileNameIsBlank()
    {
        var containerMock = new Mock<BlobContainerClient>(MockBehavior.Strict);
        using var storage = new AzureBlobAttachmentStorage(containerMock.Object);

        var stream = await storage.OpenReadAsync("   ");

        Assert.Null(stream);
    }

    [Fact]
    public async Task OpenReadAsync_ReturnsNull_WhenBlobNotFound()
    {
        var containerMock = new Mock<BlobContainerClient>();
        var blobMock = new Mock<BlobClient>(MockBehavior.Strict);

        containerMock
            .Setup(c => c.CreateIfNotExistsAsync(
                PublicAccessType.None,
                It.IsAny<IDictionary<string, string>?>(),
                It.IsAny<BlobContainerEncryptionScopeOptions?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Mock.Of<Response<BlobContainerInfo>>());

        containerMock
            .Setup(c => c.GetBlobClient("missing.png"))
            .Returns(blobMock.Object);

        blobMock
            .Setup(b => b.OpenReadAsync(
                It.IsAny<BlobOpenReadOptions>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RequestFailedException(404, "Not found"));

        using var storage = new AzureBlobAttachmentStorage(containerMock.Object);

        var stream = await storage.OpenReadAsync("nested/path/missing.png");

        Assert.Null(stream);
        containerMock.Verify(c => c.GetBlobClient("missing.png"), Times.Once);
    }

    [Fact]
    public async Task OpenReadAsync_ReturnsStream_WhenBlobExists()
    {
        var containerMock = new Mock<BlobContainerClient>();
        var blobMock = new Mock<BlobClient>(MockBehavior.Strict);
        await using var expectedStream = new MemoryStream("hello"u8.ToArray());

        containerMock
            .Setup(c => c.CreateIfNotExistsAsync(
                PublicAccessType.None,
                It.IsAny<IDictionary<string, string>?>(),
                It.IsAny<BlobContainerEncryptionScopeOptions?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Mock.Of<Response<BlobContainerInfo>>());

        containerMock
            .Setup(c => c.GetBlobClient("file.txt"))
            .Returns(blobMock.Object);

        blobMock
            .Setup(b => b.OpenReadAsync(
                It.IsAny<BlobOpenReadOptions>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedStream);

        using var storage = new AzureBlobAttachmentStorage(containerMock.Object);

        var actualStream = await storage.OpenReadAsync("file.txt");

        Assert.Same(expectedStream, actualStream);
    }

    [Fact]
    public async Task DeleteIfExistsAsync_DeletesSafeFileNameOnlyWhenProvided()
    {
        var containerMock = new Mock<BlobContainerClient>();
        var blobMock = new Mock<BlobClient>();

        containerMock
            .Setup(c => c.GetBlobClient("photo.jpg"))
            .Returns(blobMock.Object);

        blobMock
            .Setup(b => b.DeleteIfExistsAsync(
                DeleteSnapshotsOption.None,
                It.IsAny<BlobRequestConditions?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Response.FromValue(true, Mock.Of<Response>()));

        using var storage = new AzureBlobAttachmentStorage(containerMock.Object);

        await storage.DeleteIfExistsAsync("");
        await storage.DeleteIfExistsAsync("../photo.jpg");

        containerMock.Verify(c => c.GetBlobClient("photo.jpg"), Times.Once);
        blobMock.Verify(b => b.DeleteIfExistsAsync(
            DeleteSnapshotsOption.None,
            It.IsAny<BlobRequestConditions?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void AddInfrastructure_RegistersExpectedAttachmentStorage()
    {
        var tempUploads = Path.Combine(Path.GetTempPath(), $"comments-uploads-{Guid.NewGuid():N}");

        try
        {
            var localServices = new ServiceCollection();
            localServices.AddInfrastructure(
                "Host=localhost;Database=comments_db;Username=postgres;Password=postgres",
                uploadsDirectory: tempUploads);
            using var localProvider = localServices.BuildServiceProvider();
            Assert.IsType<LocalDiskAttachmentStorage>(localProvider.GetRequiredService<IAttachmentStorage>());

            var blobServices = new ServiceCollection();
            blobServices.AddInfrastructure(
                "Host=localhost;Database=comments_db;Username=postgres;Password=postgres",
                uploadsDirectory: tempUploads,
                blobConnectionString: "UseDevelopmentStorage=true",
                blobContainerName: "attachments");
            using var blobProvider = blobServices.BuildServiceProvider();
            Assert.IsType<AzureBlobAttachmentStorage>(blobProvider.GetRequiredService<IAttachmentStorage>());
        }
        finally
        {
            if (Directory.Exists(tempUploads))
            {
                Directory.Delete(tempUploads, recursive: true);
            }
        }
    }
}
