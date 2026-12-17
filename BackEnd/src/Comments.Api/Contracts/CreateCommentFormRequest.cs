using Microsoft.AspNetCore.Http;

namespace Comments.Api.Contracts;

public class CreateCommentFormRequest
{
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? HomePage { get; set; }
    public Guid CaptchaId { get; set; }
    public string CaptchaCode { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public Guid? ParentId { get; set; }
    public IFormFile? Attachment { get; set; }
}
