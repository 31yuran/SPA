namespace Comments.Application.Security;

public interface IXhtmlCommentValidator
{
    XhtmlValidationResult ValidateAndSanitize(string rawText);
    bool IsValidHttpUrl(string url);
}
