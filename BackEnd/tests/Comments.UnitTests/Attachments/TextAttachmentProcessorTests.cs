using System.Text;
using Comments.Domain.Entities;
using Comments.Infrastructure.Attachments;

namespace Comments.UnitTests.Attachments;

public sealed class TextAttachmentProcessorTests
{
    private readonly TextAttachmentProcessor _processor = new();

    [Fact]
    public async Task ValidateAndProcess_AcceptsValidTxtFile()
    {
        var utf8Bytes = Encoding.UTF8.GetBytes("Привет, мир!\r\n\tLine 2");

        await using var stream = new MemoryStream(utf8Bytes);
        var result = await _processor.ValidateAndProcessAsync(stream, "note.txt", utf8Bytes.Length);

        Assert.True(result.IsValid);
        Assert.Equal("text/plain; charset=utf-8", result.ContentType);
        Assert.Equal(".txt", result.FileExtension);
        Assert.Equal(utf8Bytes, result.Content);
    }

    [Fact]
    public async Task ValidateAndProcess_AcceptsExact100KbAndRejectsLarger()
    {
        var maxBytes = Enumerable.Repeat((byte)'A', (int)Attachment.MaxTextSizeBytes).ToArray();
        await using var okStream = new MemoryStream(maxBytes);
        var ok = await _processor.ValidateAndProcessAsync(okStream, "exact.txt", maxBytes.Length);
        Assert.True(ok.IsValid);

        var overBytes = Enumerable.Repeat((byte)'A', (int)Attachment.MaxTextSizeBytes + 1).ToArray();
        await using var overStream = new MemoryStream(overBytes);
        var over = await _processor.ValidateAndProcessAsync(overStream, "over.txt", overBytes.Length);
        Assert.False(over.IsValid);
    }

    [Fact]
    public async Task ValidateAndProcess_RejectsWrongExtensionAndEmptyFile()
    {
        var okBytes = "hello"u8.ToArray();
        await using var htmlStream = new MemoryStream(okBytes);
        var wrongExt = await _processor.ValidateAndProcessAsync(htmlStream, "page.html", okBytes.Length);
        Assert.False(wrongExt.IsValid);

        await using var emptyStream = new MemoryStream(Array.Empty<byte>());
        var empty = await _processor.ValidateAndProcessAsync(emptyStream, "empty.txt", 0);
        Assert.False(empty.IsValid);
    }
}
