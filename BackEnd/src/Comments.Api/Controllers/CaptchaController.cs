using Comments.Application.Captcha;
using Microsoft.AspNetCore.Mvc;

namespace Comments.Api.Controllers;

[ApiController]
[Route("api/captcha")]
public class CaptchaController(ICaptchaService captchaService) : ControllerBase
{
    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    [ProducesResponseType(typeof(CaptchaChallenge), StatusCodes.Status200OK)]
    public ActionResult<CaptchaChallenge> Generate()
    {
        Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
        return Ok(captchaService.Generate());
    }
}
