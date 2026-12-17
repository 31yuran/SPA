using System.Numerics;
using System.Security.Cryptography;
using Comments.Application.Captcha;
using Microsoft.Extensions.Caching.Memory;
using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Comments.Infrastructure.Captcha;

public class ImageSharpCaptchaService(IMemoryCache cache) : ICaptchaService
{
    private const int ImageWidth = 180;
    private const int ImageHeight = 60;
    private const int CodeLength = 6;
    private static readonly TimeSpan CaptchaTtl = TimeSpan.FromMinutes(5);
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private static readonly string[] PreferredFontFamilies =
    [
        "DejaVu Sans",
        "Liberation Sans",
        "Arial",
        "Segoe UI",
        "Verdana"
    ];

    private readonly Lock _consumeLock = new();
    private readonly Font _font = ResolveFont();

    public CaptchaChallenge Generate()
    {
        var code = GenerateCode();
        var captchaId = Guid.CreateVersion7();
        var expiresAtUtc = DateTime.UtcNow.Add(CaptchaTtl);

        cache.Set(BuildCacheKey(captchaId), code, new MemoryCacheEntryOptions
        {
            AbsoluteExpiration = expiresAtUtc
        });

        var imageBytes = RenderImage(code);
        var imageBase64 = $"data:image/png;base64,{Convert.ToBase64String(imageBytes)}";

        return new CaptchaChallenge(captchaId, imageBase64, expiresAtUtc);
    }

    public bool ValidateAndConsume(Guid captchaId, string userInput)
    {
        if (captchaId == Guid.Empty || string.IsNullOrWhiteSpace(userInput))
        {
            return false;
        }

        string? expectedCode;
        var cacheKey = BuildCacheKey(captchaId);

        lock (_consumeLock)
        {
            if (!cache.TryGetValue(cacheKey, out expectedCode))
            {
                return false;
            }

            cache.Remove(cacheKey);
        }

        return string.Equals(expectedCode, userInput.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildCacheKey(Guid captchaId) => $"captcha:{captchaId:N}";

    private static string GenerateCode()
    {
        Span<char> buffer = stackalloc char[CodeLength];
        for (var i = 0; i < CodeLength; i++)
        {
            buffer[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }

        return new string(buffer);
    }

    private byte[] RenderImage(string code)
    {
        using var image = new Image<Rgba32>(ImageWidth, ImageHeight);

        image.Mutate(ctx =>
        {
            ctx.Fill(Color.FromRgb(245, 247, 250));
            DrawNoiseLines(ctx);
            DrawCharacters(ctx, code);
            DrawNoiseDots(ctx);
        });

        using var stream = new MemoryStream();
        image.SaveAsPng(stream);
        return stream.ToArray();
    }

    private static void DrawNoiseLines(IImageProcessingContext ctx)
    {
        for (var i = 0; i < 6; i++)
        {
            var x1 = RandomNumberGenerator.GetInt32(0, ImageWidth / 3);
            var y1 = RandomNumberGenerator.GetInt32(5, ImageHeight - 5);
            var x2 = RandomNumberGenerator.GetInt32(ImageWidth * 2 / 3, ImageWidth);
            var y2 = RandomNumberGenerator.GetInt32(5, ImageHeight - 5);

            var color = Color.FromRgb(
                (byte)RandomNumberGenerator.GetInt32(150, 210),
                (byte)RandomNumberGenerator.GetInt32(150, 210),
                (byte)RandomNumberGenerator.GetInt32(150, 210));

            ctx.DrawLine(color, 1.5f, new PointF(x1, y1), new PointF(x2, y2));
        }
    }

    private void DrawCharacters(IImageProcessingContext ctx, string code)
    {
        const float stepX = (ImageWidth - 28f) / CodeLength;

        for (var i = 0; i < code.Length; i++)
        {
            var angleDegrees = RandomNumberGenerator.GetInt32(-22, 23);
            var angleRadians = angleDegrees * MathF.PI / 180f;
            var centerX = 22f + i * stepX + RandomNumberGenerator.GetInt32(-3, 4);
            var centerY = ImageHeight / 2f + RandomNumberGenerator.GetInt32(-5, 6);

            var color = Color.FromRgb(
                (byte)RandomNumberGenerator.GetInt32(25, 110),
                (byte)RandomNumberGenerator.GetInt32(25, 110),
                (byte)RandomNumberGenerator.GetInt32(40, 130));

            var textOptions = new RichTextOptions(_font)
            {
                Origin = PointF.Empty,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            ctx.SetDrawingTransform(
                Matrix3x2.CreateRotation(angleRadians) * Matrix3x2.CreateTranslation(centerX, centerY));
            ctx.DrawText(textOptions, code[i].ToString(), color);
        }

        ctx.SetDrawingTransform(Matrix3x2.Identity);
    }

    private static void DrawNoiseDots(IImageProcessingContext ctx)
    {
        for (var i = 0; i < 65; i++)
        {
            var x = RandomNumberGenerator.GetInt32(0, ImageWidth);
            var y = RandomNumberGenerator.GetInt32(0, ImageHeight);
            var color = Color.FromRgb(
                (byte)RandomNumberGenerator.GetInt32(110, 200),
                (byte)RandomNumberGenerator.GetInt32(110, 200),
                (byte)RandomNumberGenerator.GetInt32(110, 200));

            ctx.Fill(color, new EllipsePolygon(x, y, 1.2f));
        }
    }

    private static Font ResolveFont()
    {
        foreach (var familyName in PreferredFontFamilies)
        {
            if (SystemFonts.TryGet(familyName, out var family))
            {
                return family.CreateFont(30, FontStyle.Bold);
            }
        }

        var fallbackFamily = SystemFonts.Families.FirstOrDefault();
        if (fallbackFamily != default)
        {
            return fallbackFamily.CreateFont(30, FontStyle.Bold);
        }

        throw new InvalidOperationException(
            "No system fonts found. Install 'fonts-dejavu-core' (Linux) or ensure system fonts are available.");
    }
}
