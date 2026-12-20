namespace Comments.Application.Comments.Contracts;

public class CommentFilter
{
    public string? UserName { get; set; }
    public string? Email { get; set; }
    public DateTimeOffset? DateFrom { get; set; }
    public DateTimeOffset? DateTo { get; set; }
}
