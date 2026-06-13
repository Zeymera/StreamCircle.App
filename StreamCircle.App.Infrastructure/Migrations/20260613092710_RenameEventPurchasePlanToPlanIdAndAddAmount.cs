using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StreamCircle.App.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RenameEventPurchasePlanToPlanIdAndAddAmount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Plan",
                table: "EventPurchases",
                newName: "PlanId");

            migrationBuilder.AddColumn<decimal>(
                name: "Amount",
                table: "EventPurchases",
                type: "numeric(10,2)",
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Amount",
                table: "EventPurchases");

            migrationBuilder.RenameColumn(
                name: "PlanId",
                table: "EventPurchases",
                newName: "Plan");
        }
    }
}
