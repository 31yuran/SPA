using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Comments.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261217123212_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "client_identities",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                email = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                home_page = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                ip_address = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: false),
                user_agent = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_client_identities", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "comments",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                root_id = table.Column<Guid>(type: "uuid", nullable: true),
                author_id = table.Column<Guid>(type: "uuid", nullable: false),
                raw_text = table.Column<string>(type: "text", nullable: false),
                sanitized_html = table.Column<string>(type: "text", nullable: false),
                depth = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_comments", x => x.id);
                table.ForeignKey(
                    name: "fk_comments_author",
                    column: x => x.author_id,
                    principalTable: "client_identities",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_comments_parent",
                    column: x => x.parent_id,
                    principalTable: "comments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_comments_root",
                    column: x => x.root_id,
                    principalTable: "comments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "attachments",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                comment_id = table.Column<Guid>(type: "uuid", nullable: false),
                attachment_type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                original_file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                stored_file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                size_bytes = table.Column<long>(type: "bigint", nullable: false),
                width = table.Column<int>(type: "integer", nullable: true),
                height = table.Column<int>(type: "integer", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_attachments", x => x.id);
                table.ForeignKey(
                    name: "fk_attachments_comment",
                    column: x => x.comment_id,
                    principalTable: "comments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "uq_attachments_comment_id",
            table: "attachments",
            column: "comment_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "uq_attachments_stored_file_name",
            table: "attachments",
            column: "stored_file_name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "idx_client_identities_email",
            table: "client_identities",
            column: "email");

        migrationBuilder.CreateIndex(
            name: "idx_client_identities_user_name",
            table: "client_identities",
            column: "user_name");

        migrationBuilder.CreateIndex(
            name: "idx_comments_author_id",
            table: "comments",
            column: "author_id");

        migrationBuilder.CreateIndex(
            name: "idx_comments_parent_created_at",
            table: "comments",
            columns: new[] { "parent_id", "created_at" });

        migrationBuilder.CreateIndex(
            name: "idx_comments_root_id",
            table: "comments",
            column: "root_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "attachments");

        migrationBuilder.DropTable(
            name: "comments");

        migrationBuilder.DropTable(
            name: "client_identities");
    }
}
