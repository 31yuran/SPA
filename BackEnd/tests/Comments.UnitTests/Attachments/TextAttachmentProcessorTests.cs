using System.Text;
using Comments.Domain.Entities;
using Comments.Infrastructure.Attachments;

namespace Comments.UnitTests.Attachments;

public sealed class TextAttachmentProcessorTests
{
    private readonly TextAttachmentProcessor _processor = new();

    [Fact]
    public async Task ValidateAndProcess_AcceptsValidUtf8AndStripsBom()
    {
        const string content = "Привет, мир!\r\n\tLine 2";
        var utf8Bytes = Encoding.UTF8.GetBytes(content);
        var withBom = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(utf8Bytes).ToArray();

        await using var stream = new MemoryStream(withBom);
        var result = await _processor.ValidateAndProcessAsync(stream, "note.txt", withBom.Length);

        Assert.True(result.IsValid);
        Assert.Equal("text/plain; charset=utf-8", result.ContentType);
        Assert.Equal(".txt", result.FileExtension);
        Assert.Equal(content, Encoding.UTF8.GetString(result.Content!));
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
    public async Task ValidateAndProcess_RejectsBinaryNullBytesInvalidUtf8AndWrongExtension()
    {
        var binaryBytes = new byte[] { 0x4D, 0x5A, 0x00, 0x03 };
        await using var binaryStream = new MemoryStream(binaryBytes);
        var binaryResult = await _processor.ValidateAndProcessAsync(binaryStream, "malware.txt", binaryBytes.Length);
        Assert.False(binaryResult.IsValid);

        var invalidUtf8 = new byte[] { 0xFF, 0xFE, 0x80, 0x81 };
        await using var invalidStream = new MemoryStream(invalidUtf8);
        var invalidUtf8Result = await _processor.ValidateAndProcessAsync(invalidStream, "bad.txt", invalidUtf8.Length);
        Assert.False(invalidUtf8Result.IsValid);

        var okBytes = "hello"u8.ToArray();
        await using var htmlStream = new MemoryStream(okBytes);
        var wrongExt = await _processor.ValidateAndProcessAsync(htmlStream, "page.html", okBytes.Length);
        Assert.False(wrongExt.IsValid);
    }
}
