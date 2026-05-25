using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StreamCircle.App.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEventArchiveReminderFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ArchiveReminderSentAt",
                table: "Events",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TerminalStatusAt",
                table: "Events",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Events_Status_ArchiveReminderSentAt_TerminalStatusAt",
                table: "Events",
                columns: new[] { "Status", "ArchiveReminderSentAt", "TerminalStatusAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Events_Status_ArchiveReminderSentAt_TerminalStatusAt",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "ArchiveReminderSentAt",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "TerminalStatusAt",
                table: "Events");
        }
    }
}
