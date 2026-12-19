namespace Comments.Api.GraphQL.Types;

public sealed record AuthorGraphType(
    Guid Id,
    string UserName,
    string Email,
    string? HomePage);
