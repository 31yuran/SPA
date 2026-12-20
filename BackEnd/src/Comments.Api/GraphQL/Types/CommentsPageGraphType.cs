namespace Comments.Api.GraphQL.Types;

public class CommentsPageGraphType
{
    public IReadOnlyList<CommentGraphType> Items { get; set; } = Array.Empty<CommentGraphType>();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
}
