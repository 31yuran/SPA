using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Services;

namespace Comments.Api.GraphQL;

public class CommentMutations
{
    public PreviewCommentResult PreviewComment(string text
        , [Service] ICommentService commentService) => commentService.Preview(text);
}
