using Comments.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Comments.Infrastructure.Persistence.Configurations;

public sealed class CommentConfiguration : IEntityTypeConfiguration<Comment>
{
    public void Configure(EntityTypeBuilder<Comment> builder)
    {
        builder.ToTable("comments");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(x => x.ParentId)
            .HasColumnName("parent_id");

        builder.Property(x => x.RootId)
            .HasColumnName("root_id");

        builder.Property(x => x.AuthorId)
            .HasColumnName("author_id")
            .IsRequired();

        builder.Property(x => x.RawText)
            .HasColumnName("raw_text")
            .IsRequired();

        builder.Property(x => x.SanitizedHtml)
            .HasColumnName("sanitized_html")
            .IsRequired();

        builder.Property(x => x.Depth)
            .HasColumnName("depth")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.HasOne(x => x.Author)
            .WithMany(x => x.Comments)
            .HasForeignKey(x => x.AuthorId)
            .HasConstraintName("fk_comments_author")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Parent)
            .WithMany(x => x.Replies)
            .HasForeignKey(x => x.ParentId)
            .HasConstraintName("fk_comments_parent")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Root)
            .WithMany()
            .HasForeignKey(x => x.RootId)
            .HasConstraintName("fk_comments_root")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.ParentId, x.CreatedAt })
            .HasDatabaseName("idx_comments_parent_created_at");

        builder.HasIndex(x => x.RootId)
            .HasDatabaseName("idx_comments_root_id");

        builder.HasIndex(x => x.AuthorId)
            .HasDatabaseName("idx_comments_author_id");
    }
}
