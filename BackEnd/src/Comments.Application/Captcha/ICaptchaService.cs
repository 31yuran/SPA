namespace Comments.Application.Captcha;

public interface ICaptchaService
{
    CaptchaChallenge Generate();
    bool ValidateAndConsume(Guid captchaId, string userInput);
}

public record CaptchaChallenge(
    Guid CaptchaId,
    string ImageBase64,
    DateTime ExpiresAtUtc);

