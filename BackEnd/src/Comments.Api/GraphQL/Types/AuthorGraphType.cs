namespace Comments.Api.GraphQL.Types;

public class AuthorGraphType
{
    public Guid Id { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? HomePage { get; set; }
}
