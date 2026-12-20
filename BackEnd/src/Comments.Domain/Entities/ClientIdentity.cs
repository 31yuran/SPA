using System.Xml.Linq;

namespace Comments.Domain.Entities;

public sealed class ClientIdentity
{
    private readonly List<Comment> _comments = new();

    private ClientIdentity() { }

    public Guid Id { get; private set; }
    public string UserName { get; private set; } = null!;
    public string Email { get; private set; } = null!;
    public string? HomePage { get; private set; }
    public string IpAddress { get; private set; } = null!;
    public string UserAgent { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }

    public IReadOnlyCollection<Comment> Comments => _comments.AsReadOnly();

    public static ClientIdentity Create(
        string userName,
        string email,
        string? homePage,
        string ipAddress,
        string userAgent,
        DateTime? createdAt = null)
    {
        return new ClientIdentity
        {
            Id = Guid.CreateVersion7(),
            UserName = userName.Trim(),
            Email = email.Trim(),
            HomePage = string.IsNullOrWhiteSpace(homePage) ? null : homePage.Trim(),
            IpAddress = ipAddress.Trim(),
            UserAgent = userAgent.Trim(),
            CreatedAt = createdAt ?? DateTime.UtcNow
        };
    }
}
