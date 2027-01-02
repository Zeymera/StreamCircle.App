using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StreamCircle.App.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddOutboxEmailTraceParent : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "TraceParent",
            table: "OutboxEmails",
            type: "character varying(55)",
            maxLength: 55,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "TraceParent",
            table: "OutboxEmails");
    }
}
