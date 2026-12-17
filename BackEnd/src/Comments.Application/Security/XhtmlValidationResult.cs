namespace Comments.Application.Security;

public sealed record XhtmlValidationResult(
    bool IsValid,
    string? SanitizedHtml,
    IReadOnlyList<string> Errors)
{
    public static XhtmlValidationResult Success(string sanitizedHtml) =>
        new(true, sanitizedHtml, []);

    public static XhtmlValidationResult Failure(params string[] errors) =>
        new(false, null, errors);
}
