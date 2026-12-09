using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BugTrack.Api.Migrations
{
    /// <inheritdoc />
    public partial class RemoveFixSubmissionDescriptionAndAttachments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Attachments_FixSubmissions_FixSubmissionId",
                table: "Attachments");

            migrationBuilder.DropIndex(
                name: "IX_Attachments_FixSubmissionId",
                table: "Attachments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Attachment_SingleOwner",
                table: "Attachments");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "FixSubmissions");

            migrationBuilder.DropColumn(
                name: "FixSubmissionId",
                table: "Attachments");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Attachment_SingleOwner",
                table: "Attachments",
                sql: "num_nonnulls(\"MessageId\", \"TicketId\") = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Attachment_SingleOwner",
                table: "Attachments");

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "FixSubmissions",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "FixSubmissionId",
                table: "Attachments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_FixSubmissionId",
                table: "Attachments",
                column: "FixSubmissionId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Attachment_SingleOwner",
                table: "Attachments",
                sql: "num_nonnulls(\"MessageId\", \"TicketId\", \"FixSubmissionId\") = 1");

            migrationBuilder.AddForeignKey(
                name: "FK_Attachments_FixSubmissions_FixSubmissionId",
                table: "Attachments",
                column: "FixSubmissionId",
                principalTable: "FixSubmissions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
