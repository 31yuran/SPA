namespace Comments.Infrastructure.Captcha;

public interface ICaptchaStore
{
    void Save(Guid captchaId, string code, DateTime expiresAtUtc);
    string? Take(Guid captchaId);
}