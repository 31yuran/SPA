namespace Comments.Api.GraphQL.Types;

public sealed record PreviewCommentPayload(
    bool IsValid,
    string? SanitizedHtml,
    IReadOnlyList<string> Errors);
