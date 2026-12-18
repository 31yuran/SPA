using Comments.Infrastructure.Captcha;
using Microsoft.Extensions.Caching.Memory;
using SixLabors.ImageSharp;

namespace Comments.UnitTests.Captcha;

public class ImageSharpCaptchaServiceTests
{
    [Fact]
    public void Generate_ProducesValidPngImageAndStoresCodeInCache()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new ImageSharpCaptchaService(new MemoryCaptchaStore(cache));

        var challenge = service.Generate();

        Assert.NotEqual(Guid.Empty, challenge.CaptchaId);
        Assert.True(challenge.ExpiresAtUtc > DateTime.UtcNow);
        Assert.StartsWith("data:image/png;base64,", challenge.ImageBase64, StringComparison.Ordinal);

        var base64Payload = challenge.ImageBase64["data:image/png;base64,".Length..];
        var pngBytes = Convert.FromBase64String(base64Payload);
        var info = Image.Identify(pngBytes);

        Assert.Equal(180, info.Width);
        Assert.Equal(60, info.Height);

        var cachedCode = cache.Get<string>($"captcha:{challenge.CaptchaId:N}");
        Assert.False(string.IsNullOrWhiteSpace(cachedCode));
        Assert.Equal(6, cachedCode.Length);
    }

    [Fact]
    public void ValidateAndConsume_MatchesCaseInsensitivelyAndIsOneTimeUse()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new ImageSharpCaptchaService(new MemoryCaptchaStore(cache));

        var challenge = service.Generate();
        var storedCode = cache.Get<string>($"captcha:{challenge.CaptchaId:N}")!;

        var firstAttempt = service.ValidateAndConsume(challenge.CaptchaId, $"  {storedCode.ToLowerInvariant()}  ");
        var secondAttempt = service.ValidateAndConsume(challenge.CaptchaId, storedCode);

        Assert.True(firstAttempt);
        Assert.False(secondAttempt);
    }

    [Fact]
    public void ValidateAndConsume_ConsumesEntryEvenOnWrongCode()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new ImageSharpCaptchaService(new MemoryCaptchaStore(cache));

        var challenge = service.Generate();
        var storedCode = cache.Get<string>($"captcha:{challenge.CaptchaId:N}")!;

        var wrongAttempt = service.ValidateAndConsume(challenge.CaptchaId, "WRONG1");
        var subsequentCorrectAttempt = service.ValidateAndConsume(challenge.CaptchaId, storedCode);

        Assert.False(wrongAttempt);
        Assert.False(subsequentCorrectAttempt);
    }

    [Fact]
    public void ValidateAndConsume_RejectsEmptyOrUnknownIds()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new ImageSharpCaptchaService(new MemoryCaptchaStore(cache));

        Assert.False(service.ValidateAndConsume(Guid.Empty, "ABC123"));
        Assert.False(service.ValidateAndConsume(Guid.CreateVersion7(), "ABC123"));
        Assert.False(service.ValidateAndConsume(Guid.CreateVersion7(), "   "));
    }
}
