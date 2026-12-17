using Comments.Domain.Entities;
using Comments.Domain.Enums;

namespace Comments.UnitTests.Domain;

public class CommentAndAttachmentTests
{
    [Fact]
    public void ClientIdentity_Create_TrimsValuesAndNormalizesBlankHomePage()
    {
        var identity = ClientIdentity.Create(
            "  User123  ",
            "  user@example.com  ",
            "   ",
            " 127.0.0.1 ",
            " Mozilla/5.0 ");

        Assert.NotEqual(Guid.Empty, identity.Id);
        Assert.Equal("User123", identity.UserName);
        Assert.Equal("user@example.com", identity.Email);
        Assert.Null(identity.HomePage);
        Assert.Equal("127.0.0.1", identity.IpAddress);
        Assert.Equal("Mozilla/5.0", identity.UserAgent);
    }

    [Fact]
    public void Comment_CreateRoot_SetsDepthZeroAndNullParents()
    {
        var authorId = Guid.CreateVersion7();

        var root = Comment.CreateRoot(authorId, "Hello", "Hello");

        Assert.NotEqual(Guid.Empty, root.Id);
        Assert.Equal(authorId, root.AuthorId);
        Assert.Null(root.ParentId);
        Assert.Null(root.RootId);
        Assert.Equal(0, root.Depth);
    }

    [Fact]
    public void Comment_CreateReply_PreservesRootIdAcrossMultipleNestingLevels()
    {
        var authorId = Guid.CreateVersion7();
        var root = Comment.CreateRoot(authorId, "Root", "Root");

        var firstReply = Comment.CreateReply(root, authorId, "Reply 1", "Reply 1");
        var secondReply = Comment.CreateReply(firstReply, authorId, "Reply 2", "Reply 2");

        Assert.Equal(root.Id, firstReply.ParentId);
        Assert.Equal(root.Id, firstReply.RootId);
        Assert.Equal(1, firstReply.Depth);

        Assert.Equal(firstReply.Id, secondReply.ParentId);
        Assert.Equal(root.Id, secondReply.RootId);
        Assert.Equal(2, secondReply.Depth);
    }

    [Fact]
    public void Comment_CreateRoot_RejectsEmptyAuthorOrWhitespaceText()
    {
        Assert.Throws<ArgumentException>(() => Comment.CreateRoot(Guid.Empty, "Hello", "Hello"));
        Assert.Throws<ArgumentException>(() => Comment.CreateRoot(Guid.CreateVersion7(), "   ", "Hello"));
    }

    [Fact]
    public void Comment_SetAttachment_AllowsSingleAttachmentAndRejectsSecond()
    {
        var comment = Comment.CreateRoot(Guid.CreateVersion7(), "With file", "With file");
        var first = Attachment.CreateText(comment.Id, "note.txt", "abc.txt", "text/plain; charset=utf-8", 128);
        var second = Attachment.CreateText(comment.Id, "note2.txt", "def.txt", "text/plain; charset=utf-8", 64);

        comment.SetAttachment(first);

        Assert.Same(first, comment.Attachment);
        Assert.Throws<InvalidOperationException>(() => comment.SetAttachment(second));
    }

    [Theory]
    [InlineData(320, 240)]
    [InlineData(120, 90)]
    public void Attachment_CreateImage_AcceptsDimensionsWithinLimit(int width, int height)
    {
        var commentId = Guid.CreateVersion7();

        var attachment = Attachment.CreateImage(
            commentId,
            "photo.png",
            "stored.png",
            "image/png",
            2048,
            width,
            height);

        Assert.Equal(AttachmentType.Image, attachment.AttachmentType);
        Assert.Equal(width, attachment.Width);
        Assert.Equal(height, attachment.Height);
    }

    [Theory]
    [InlineData(321, 240)]
    [InlineData(320, 241)]
    [InlineData(0, 100)]
    [InlineData(100, 0)]
    public void Attachment_CreateImage_RejectsInvalidDimensions(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Attachment.CreateImage(
                Guid.CreateVersion7(),
                "photo.png",
                "stored.png",
                "image/png",
                1024,
                width,
                height));
    }

    [Fact]
    public void Attachment_CreateText_Enforces100KbLimit()
    {
        var commentId = Guid.CreateVersion7();

        var valid = Attachment.CreateText(
            commentId,
            "readme.txt",
            "stored.txt",
            "text/plain; charset=utf-8",
            Attachment.MaxTextSizeBytes);

        Assert.Equal(AttachmentType.Text, valid.AttachmentType);
        Assert.Null(valid.Width);
        Assert.Null(valid.Height);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Attachment.CreateText(
                commentId,
                "too_big.txt",
                "stored2.txt",
                "text/plain; charset=utf-8",
                Attachment.MaxTextSizeBytes + 1));
    }
}
