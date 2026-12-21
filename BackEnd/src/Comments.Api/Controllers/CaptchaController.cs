using Comments.Application.Captcha;
using Microsoft.AspNetCore.Mvc;

namespace Comments.Api.Controllers;

[ApiController]
[Route("api/captcha")]
public class CaptchaController : ControllerBase
{
    private readonly ICaptchaService _captchaService;

    public CaptchaController(ICaptchaService captchaService)
    {
        _captchaService = captchaService;
    }

    [HttpGet]
    public ActionResult<CaptchaChallenge> Generate()
    {
        Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
        return Ok(_captchaService.Generate());
    }
}
