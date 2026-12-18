namespace Comments.Application.Captcha;

public interface ICaptchaService
{
    CaptchaChallenge Generate();
    bool ValidateAndConsume(Guid captchaId, string userInput);
}
