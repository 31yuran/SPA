using Comments.Api.Contracts;
using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Interfaces;
using Comments.Application.Comments.Services;
using Microsoft.AspNetCore.Mvc;

namespace Comments.Api.Controllers;

[ApiController]
[Route("api/comments")]
public class CommentsController : ControllerBase
{
    private readonly ICommentService _commentService;
    private readonly ICommentSearchService _searchService;

    public CommentsController(ICommentService commentService, ICommentSearchService searchService)
    {
        _commentService = commentService;
        _searchService = searchService;
    }

    [HttpGet("search")]
    [ProducesResponseType(typeof(IReadOnlyList<CommentSearchHitDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CommentSearchHitDto>>> Search(
        [FromQuery] string q = "",
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return Ok(Array.Empty<CommentSearchHitDto>());
        }

        var hits = await _searchService.SearchAsync(q.Trim(), Math.Clamp(limit, 1, 50), cancellationToken);
        return Ok(hits);
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<CommentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<CommentDto>>> GetComments(
        [FromQuery] CommentSortField sortBy = CommentSortField.CreatedAt,
        [FromQuery] SortDirection sortDir = SortDirection.Desc,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = CommentService.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        var result = await _commentService.GetCommentsAsync(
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
    [ProducesResponseType(typeof(CommentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CommentDto>> CreateComment(
        [FromForm] CreateCommentFormRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var attachmentStream = request.Attachment?.OpenReadStream();
        var attachmentInput = request.Attachment is null || attachmentStream is null
            ? null
            : new UploadedAttachmentInput
            {
                ContentStream = attachmentStream,
                FileName = request.Attachment.FileName,
                ContentType = request.Attachment.ContentType,
                SizeBytes = request.Attachment.Length
            };

        var command = new CreateCommentCommand
        {
            UserName = request.UserName,
            Email = request.Email,
            HomePage = request.HomePage,
            CaptchaId = request.CaptchaId,
            CaptchaCode = request.CaptchaCode,
            Text = request.Text,
            ParentId = request.ParentId,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            UserAgent = Request.Headers.UserAgent.ToString(),
            Attachment = attachmentInput
        };

        var result = await _commentService.CreateAsync(command, cancellationToken);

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
        var result = _commentService.Preview(request.Text);
        if (!result.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(
                new Dictionary<string, string[]> { ["text"] = result.Errors.ToArray() }));
        }

        return Ok(new { sanitizedHtml = result.SanitizedHtml });
    }

    [HttpPost("fill")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult> FillDatabase(
        [FromQuery] int count = 25,
        CancellationToken cancellationToken = default)
    {
        var added = await _commentService.FillDB(count, cancellationToken);
        return Ok(new { added });
    }

    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteAll(CancellationToken cancellationToken = default)
    {
        await _commentService.DeleteAllAsync(cancellationToken);
        return NoContent();
    }
}
