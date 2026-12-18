namespace Comments.Application.Captcha;

public record CaptchaChallenge(
    Guid CaptchaId,
    string ImageBase64,
    DateTime ExpiresAtUtc);
