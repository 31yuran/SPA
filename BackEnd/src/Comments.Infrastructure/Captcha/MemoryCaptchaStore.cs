using Microsoft.Extensions.Caching.Memory;

namespace Comments.Infrastructure.Captcha;

public sealed class MemoryCaptchaStore : ICaptchaStore
{
    private readonly IMemoryCache _cache;
    private readonly object _lock = new();

    public MemoryCaptchaStore(IMemoryCache cache)
    {
        _cache = cache;
    }

    public void Save(Guid captchaId, string code, DateTime expiresAtUtc)
    {
        _cache.Set(BuildKey(captchaId), code, new MemoryCacheEntryOptions
        {
            AbsoluteExpiration = expiresAtUtc
        });
    }

    public string? Take(Guid captchaId)
    {
        var key = BuildKey(captchaId);
        lock (_lock)
        {
            if (!_cache.TryGetValue(key, out string? code))
            {
                return null;
            }

            _cache.Remove(key);
            return code;
        }
    }

    private static string BuildKey(Guid captchaId) => $"captcha:{captchaId:N}";
}
