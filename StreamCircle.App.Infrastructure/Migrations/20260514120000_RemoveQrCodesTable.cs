using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace StreamCircle.App.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RemoveQrCodesTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "QrCodes");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "QrCodes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EventId    = table.Column<Guid>(type: "uuid", nullable: false),
                    ContentUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QrCodes", x => x.Id);
                    table.ForeignKey(
                        name:            "FK_QrCodes_Events_EventId",
                        column:          x => x.EventId,
                        principalTable:  "Events",
                        principalColumn: "Id",
                        onDelete:        ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name:    "IX_QrCodes_EventId",
                table:   "QrCodes",
                column:  "EventId",
                unique:  true);
        }
    }
}
