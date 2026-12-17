namespace Comments.Application.Comments.Contracts;

public record CreateCommentResult(
    bool Succeeded,
    bool ParentNotFound,
    CommentThreadDto? Comment,
    IReadOnlyDictionary<string, string[]> Errors)
{
    public static CreateCommentResult Success(CommentThreadDto comment) =>
        new(true, false, comment, new Dictionary<string, string[]>());

    public static CreateCommentResult NotFoundParent(Guid parentId) =>
        new(false, true, null, new Dictionary<string, string[]>
        {
            ["parentId"] = [$"Parent comment '{parentId}' was not found."]
        });

    public static CreateCommentResult ValidationFailure(IReadOnlyDictionary<string, string[]> errors) =>
        new(false, false, null, errors);
}
