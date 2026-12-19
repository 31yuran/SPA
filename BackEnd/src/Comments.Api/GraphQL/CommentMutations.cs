using Comments.Api.GraphQL.Types;
using Comments.Application.Comments.Services;

namespace Comments.Api.GraphQL;

public sealed class CommentMutations
{
    public PreviewCommentPayload PreviewComment(
        string text,
        [Service] ICommentService commentService)
    {
        var result = commentService.Preview(text);
        return new PreviewCommentPayload(result.IsValid, result.SanitizedHtml, result.Errors);
    }
}
