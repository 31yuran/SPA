using Comments.Api.Contracts;
using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Services;
using Microsoft.AspNetCore.Mvc;

namespace Comments.Api.Controllers;

[ApiController]
[Route("api/comments")]
public class CommentsController(ICommentService commentService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<CommentThreadDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<CommentThreadDto>>> GetComments(
        [FromQuery] CommentSortField sortBy = CommentSortField.CreatedAt,
        [FromQuery] SortDirection sortDir = SortDirection.Desc,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = CommentService.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        var result = await commentService.GetCommentsAsync(
            sortBy,
            sortDir,
            page,
            pageSize,
            cancellationToken);

        return Ok(result);
    }

    [HttpPost]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
    [ProducesResponseType(typeof(CommentThreadDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CommentThreadDto>> CreateComment(
        [FromForm] CreateCommentFormRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var attachmentStream = request.Attachment?.OpenReadStream();
        var attachmentInput = request.Attachment is null || attachmentStream is null
            ? null
            : new UploadedAttachmentInput(
                attachmentStream,
                request.Attachment.FileName,
                request.Attachment.ContentType,
                request.Attachment.Length);

        var command = new CreateCommentCommand(
            request.UserName,
            request.Email,
            request.HomePage,
            request.CaptchaId,
            request.CaptchaCode,
            request.Text,
            request.ParentId,
            HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            Request.Headers.UserAgent.ToString(),
            attachmentInput);

        var result = await commentService.CreateAsync(command, cancellationToken);

        if (result.ParentNotFound)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Parent comment not found",
                Detail = result.Errors.TryGetValue("parentId", out var messages)
                    ? messages.FirstOrDefault()
                    : "Parent comment was not found."
            });
        }

        if (!result.Succeeded || result.Comment is null)
        {
            return ValidationProblem(new ValidationProblemDetails(
                result.Errors.ToDictionary(kvp => kvp.Key, kvp => kvp.Value)));
        }

        return Created($"/api/comments/{result.Comment.Id}", result.Comment);
    }

    [HttpPost("preview")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public ActionResult Preview([FromBody] PreviewCommentRequest request)
    {
        var result = commentService.Preview(request.Text);
        if (!result.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(
                new Dictionary<string, string[]> { ["text"] = [.. result.Errors] }));
        }

        return Ok(new { sanitizedHtml = result.SanitizedHtml });
    }
}
