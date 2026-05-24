using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StreamCircle.App.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStreamPhash : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Streams_EventId",
                table: "Streams");

            migrationBuilder.AddColumn<Guid>(
                name: "DuplicateOfFileId",
                table: "Streams",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "Phash",
                table: "Streams",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Streams_EventId_Phash",
                table: "Streams",
                columns: new[] { "EventId", "Phash" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Streams_EventId_Phash",
                table: "Streams");

            migrationBuilder.DropColumn(
                name: "DuplicateOfFileId",
                table: "Streams");

            migrationBuilder.DropColumn(
                name: "Phash",
                table: "Streams");

            migrationBuilder.CreateIndex(
                name: "IX_Streams_EventId",
                table: "Streams",
                column: "EventId");
        }
    }
}
