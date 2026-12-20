namespace Comments.Api.GraphQL.Types;

public class PreviewCommentPayload
{
    public bool IsValid { get; set; }
    public string? SanitizedHtml { get; set; }
    public IReadOnlyList<string> Errors { get; set; } = Array.Empty<string>();
}
