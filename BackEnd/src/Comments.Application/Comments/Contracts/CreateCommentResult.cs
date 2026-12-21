namespace Comments.Application.Comments.Contracts;

public class CreateCommentResult
{
    public bool Succeeded { get; set; }
    public bool ParentNotFound { get; set; }
    public CommentDto? Comment { get; set; }
    public IReadOnlyDictionary<string, string[]> Errors { get; set; } = new Dictionary<string, string[]>();

    public static CreateCommentResult Success(CommentDto comment) =>
        new()
        {
            Succeeded = true,
            ParentNotFound = false,
            Comment = comment,
            Errors = new Dictionary<string, string[]>()
        };

    public static CreateCommentResult NotFoundParent(Guid parentId) =>
        new()
        {
            Succeeded = false,
            ParentNotFound = true,
            Comment = null,
            Errors = new Dictionary<string, string[]>
            {
                ["parentId"] = new[] { $"Parent comment '{parentId}' was not found." }
            }
        };

    public static CreateCommentResult ValidationFailure(IReadOnlyDictionary<string, string[]> errors) =>
        new()
        {
            Succeeded = false,
            ParentNotFound = false,
            Comment = null,
            Errors = errors
        };
}
