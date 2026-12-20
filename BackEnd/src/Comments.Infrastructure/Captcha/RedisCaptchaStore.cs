using StackExchange.Redis;

namespace Comments.Infrastructure.Captcha;

public sealed class RedisCaptchaStore : ICaptchaStore
{
    private readonly IConnectionMultiplexer _redis;

    public RedisCaptchaStore(IConnectionMultiplexer redis)
    {
        _redis = redis;
    }

    public void Save(Guid captchaId, string code, DateTime expiresAtUtc)
    {
        var ttl = expiresAtUtc - DateTime.UtcNow;
        if (ttl <= TimeSpan.Zero)
        {
            return;
        }

        _redis.GetDatabase().StringSet(BuildKey(captchaId), code, ttl);
    }

    public string? Take(Guid captchaId)
    {
        var value = _redis.GetDatabase().StringGetDelete(BuildKey(captchaId));
        return value.HasValue ? value.ToString() : null;
    }

    private static string BuildKey(Guid captchaId) => $"captcha:{captchaId:N}";
}