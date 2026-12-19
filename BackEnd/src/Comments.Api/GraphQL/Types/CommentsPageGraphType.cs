namespace Comments.Api.GraphQL.Types;

public sealed record CommentsPageGraphType(
    IReadOnlyList<CommentGraphType> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
