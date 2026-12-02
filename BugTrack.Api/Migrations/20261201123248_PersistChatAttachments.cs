using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BugTrack.Api.Migrations
{
    /// <inheritdoc />
    public partial class PersistChatAttachments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "Content",
                table: "Attachments",
                type: "bytea",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Content",
                table: "Attachments");
        }
    }
}
