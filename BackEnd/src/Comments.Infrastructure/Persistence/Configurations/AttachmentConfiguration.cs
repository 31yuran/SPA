using Comments.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Comments.Infrastructure.Persistence.Configurations;

public sealed class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    public void Configure(EntityTypeBuilder<Attachment> builder)
    {
        builder.ToTable("attachments");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(x => x.CommentId)
            .HasColumnName("comment_id")
            .IsRequired();

        builder.Property(x => x.AttachmentType)
            .HasColumnName("attachment_type")
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(x => x.OriginalFileName)
            .HasColumnName("original_file_name")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(x => x.StoredFileName)
            .HasColumnName("stored_file_name")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(x => x.ContentType)
            .HasColumnName("content_type")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.SizeBytes)
            .HasColumnName("size_bytes")
            .IsRequired();

        builder.Property(x => x.Width)
            .HasColumnName("width");

        builder.Property(x => x.Height)
            .HasColumnName("height");

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.HasOne(x => x.Comment)
            .WithOne(x => x.Attachment)
            .HasForeignKey<Attachment>(x => x.CommentId)
            .HasConstraintName("fk_attachments_comment")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.CommentId)
            .IsUnique()
            .HasDatabaseName("uq_attachments_comment_id");

        builder.HasIndex(x => x.StoredFileName)
            .IsUnique()
            .HasDatabaseName("uq_attachments_stored_file_name");
    }
}
