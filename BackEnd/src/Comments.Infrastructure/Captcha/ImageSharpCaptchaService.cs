using System.Security.Cryptography;
using Comments.Application.Captcha;
using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Comments.Infrastructure.Captcha;

public class ImageSharpCaptchaService : ICaptchaService
{
    private const int ImageWidth = 180;
    private const int ImageHeight = 60;
    private const int CodeLength = 6;
    private static readonly TimeSpan CaptchaTtl = TimeSpan.FromMinutes(10);
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private static readonly string[] PreferredFontFamilies =
    {
        "DejaVu Sans",
        "Liberation Sans",
        "Arial",
        "Segoe UI",
        "Verdana"
    };

    private readonly ICaptchaStore _store;
    private readonly Font _font = ResolveFont();

    public ImageSharpCaptchaService(ICaptchaStore store)
    {
        _store = store;
    }

    public CaptchaChallenge Generate()
    {
        var code = GenerateCode();
        var captchaId = Guid.NewGuid();
        var expiresAtUtc = DateTime.UtcNow.Add(CaptchaTtl);

        _store.Save(captchaId, code, expiresAtUtc);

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

        var expectedCode = _store.Take(captchaId);
        return expectedCode is not null &&
               string.Equals(expectedCode, userInput.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static string GenerateCode()
    {
        var buffer = new char[CodeLength];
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

            var textOptions = new RichTextOptions(_font)
            {
                Origin = new PointF(ImageWidth / 2f, ImageHeight / 2f),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            ctx.DrawText(textOptions, code, Color.FromRgb(40, 60, 110));

            for (var i = 0; i < 5; i++)
            {
                var x1 = RandomNumberGenerator.GetInt32(0, ImageWidth / 3);
                var y1 = RandomNumberGenerator.GetInt32(5, ImageHeight - 5);
                var x2 = RandomNumberGenerator.GetInt32(ImageWidth * 2 / 3, ImageWidth);
                var y2 = RandomNumberGenerator.GetInt32(5, ImageHeight - 5);
                var color = Color.FromRgb(
                    (byte)RandomNumberGenerator.GetInt32(140, 200),
                    (byte)RandomNumberGenerator.GetInt32(140, 200),
                    (byte)RandomNumberGenerator.GetInt32(140, 200));

                ctx.DrawLine(color, 1.5f, new PointF(x1, y1), new PointF(x2, y2));
            }
        });

        using var stream = new MemoryStream();
        image.SaveAsPng(stream);
        return stream.ToArray();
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
