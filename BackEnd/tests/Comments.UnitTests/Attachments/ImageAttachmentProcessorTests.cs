using System.Text;
using Comments.Infrastructure.Attachments;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Comments.UnitTests.Attachments;

public sealed class ImageAttachmentProcessorTests
{
    private readonly ImageAttachmentProcessor _processor = new();

    [Fact]
    public async Task ValidateAndProcess_KeepsSmallImageDimensionsUnchanged()
    {
        var bytes = CreatePngBytes(200, 150);
        await using var stream = new MemoryStream(bytes);

        var result = await _processor.ValidateAndProcessAsync(stream, "small.png", bytes.Length);

        Assert.True(result.IsValid);
        Assert.Equal("image/png", result.ContentType);
        Assert.Equal(".png", result.FileExtension);
        Assert.Equal(200, result.Width);
        Assert.Equal(150, result.Height);
        Assert.NotNull(result.Content);
    }

    [Theory]
    [InlineData(800, 400, 320, 160)]
    [InlineData(400, 800, 120, 240)]
    [InlineData(640, 480, 320, 240)]
    public async Task ValidateAndProcess_ProportionallyResizesOversizedImagesToMax320x240(
        int srcWidth,
        int srcHeight,
        int expectedWidth,
        int expectedHeight)
    {
        var bytes = CreatePngBytes(srcWidth, srcHeight);
        await using var stream = new MemoryStream(bytes);

        var result = await _processor.ValidateAndProcessAsync(stream, "large.png", bytes.Length);

        Assert.True(result.IsValid);
        Assert.Equal(expectedWidth, result.Width);
        Assert.Equal(expectedHeight, result.Height);

        var outputInfo = Image.Identify(result.Content!);
        Assert.Equal(expectedWidth, outputInfo.Width);
        Assert.Equal(expectedHeight, outputInfo.Height);
    }

    [Fact]
    public async Task ValidateAndProcess_UsesActualDecodedFormatWhenExtensionDiffers()
    {
        var pngBytes = CreatePngBytes(100, 100);
        await using var stream = new MemoryStream(pngBytes);

        var result = await _processor.ValidateAndProcessAsync(stream, "mislabeled.jpg", pngBytes.Length);

        Assert.True(result.IsValid);
        Assert.Equal("image/png", result.ContentType);
        Assert.Equal(".png", result.FileExtension);
    }

    [Fact]
    public async Task ValidateAndProcess_RejectsUnsupportedFormatAndCorruptedContent()
    {
        var webpBytes = CreateWebpBytes(50, 50);
        await using var webpStream = new MemoryStream(webpBytes);
        var unsupported = await _processor.ValidateAndProcessAsync(webpStream, "image.webp", webpBytes.Length);
        Assert.False(unsupported.IsValid);

        var fakeBytes = Encoding.UTF8.GetBytes("not really an image");
        await using var fakeStream = new MemoryStream(fakeBytes);
        var corrupted = await _processor.ValidateAndProcessAsync(fakeStream, "fake.png", fakeBytes.Length);
        Assert.False(corrupted.IsValid);
    }

    private static byte[] CreatePngBytes(int width, int height)
    {
        using var image = new Image<Rgba32>(width, height);
        using var ms = new MemoryStream();
        image.SaveAsPng(ms);
        return ms.ToArray();
    }

    private static byte[] CreateWebpBytes(int width, int height)
    {
        using var image = new Image<Rgba32>(width, height);
        using var ms = new MemoryStream();
        image.SaveAsWebp(ms);
        return ms.ToArray();
    }
}
