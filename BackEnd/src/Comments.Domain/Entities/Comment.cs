using System.Net.Mail;

namespace Comments.Domain.Entities;

public sealed class Comment
{
    private readonly List<Comment> _replies = new();

    private Comment() { }

    public Guid Id { get; private set; }
    public Guid? ParentId { get; private set; }
    public Guid? RootId { get; private set; }
    public Guid AuthorId { get; private set; }
    public string RawText { get; private set; } = null!;
    public string SanitizedHtml { get; private set; } = null!;
    public int Depth { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public ClientIdentity Author { get; private set; } = null!;
    public Comment? Parent { get; private set; }
    public Comment? Root { get; private set; }
    public Attachment? Attachment { get; private set; }
    public IReadOnlyCollection<Comment> Replies => _replies.AsReadOnly();

    public static Comment CreateRoot(
        Guid authorId,
        string rawText,
        string sanitizedHtml,
        DateTime? createdAt = null)
    {
        ValidateCore(authorId, rawText, sanitizedHtml);

        return new Comment
        {
            Id = Guid.CreateVersion7(),
            ParentId = null,
            RootId = null,
            AuthorId = authorId,
            RawText = rawText,
            SanitizedHtml = sanitizedHtml,
            Depth = 0,
            CreatedAt = createdAt ?? DateTime.UtcNow
        };
    }

    public static Comment CreateReply(
        Comment parent,
        Guid authorId,
        string rawText,
        string sanitizedHtml,
        DateTime? createdAt = null)
    {
        ValidateCore(authorId, rawText, sanitizedHtml);

        return new Comment
        {
            Id = Guid.CreateVersion7(),
            ParentId = parent.Id,
            RootId = parent.RootId ?? parent.Id,
            AuthorId = authorId,
            RawText = rawText,
            SanitizedHtml = sanitizedHtml,
            Depth = parent.Depth + 1,
            CreatedAt = createdAt ?? DateTime.UtcNow
        };
    }

    public void SetAttachment(Attachment attachment)
    {
        if (Attachment is not null)
        {
            throw new InvalidOperationException("A comment can have at most one attachment.");
        }

        Attachment = attachment;
    }

    private static void ValidateCore(Guid authorId, string rawText, string sanitizedHtml)
    {
        if (authorId == Guid.Empty)
        {
            throw new ArgumentException("AuthorId cannot be empty.", nameof(authorId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(rawText);
        ArgumentException.ThrowIfNullOrWhiteSpace(sanitizedHtml);
    }
}
