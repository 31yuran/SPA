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
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    [ProducesResponseType(typeof(CaptchaChallenge), StatusCodes.Status200OK)]
    public ActionResult<CaptchaChallenge> Generate()
    {
        Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
        return Ok(_captchaService.Generate());
    }
}
