using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StreamCircle.App.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEventOccasion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Occasion",
                table: "Events",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Occasion",
                table: "Events");
        }
    }
}
