using Comments.Application.Comments.Services;
using Microsoft.AspNetCore.Mvc;

namespace Comments.Api.Controllers;

[ApiController]
[Route("api/attachments")]
public class AttachmentsController(ICommentService commentService) : ControllerBase
{
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var attachment = await commentService.GetAttachmentForDownloadAsync(id, cancellationToken);
        if (attachment is null)
        {
            return NotFound();
        }

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(attachment.Value.Content, attachment.Value.Metadata.ContentType);
    }
}
