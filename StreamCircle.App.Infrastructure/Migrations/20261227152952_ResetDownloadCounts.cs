using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StreamCircle.App.Infrastructure.Migrations;

/// <inheritdoc />
/// <remarks>
/// One-off data reset. Downloads used to be counted on every view/preview/video frame capture,
/// so the stored numbers are meaningless. Only explicit downloads are counted from now on.
/// The previous values cannot be restored (Down is a no-op).
/// </remarks>
public partial class ResetDownloadCounts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""UPDATE "Streams" SET "DownloadCount" = 0 WHERE "DownloadCount" <> 0;""");
        migrationBuilder.Sql("""UPDATE "UserStats" SET "TotalDownloadCount" = 0 WHERE "TotalDownloadCount" <> 0;""");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Irreversible: the old (inflated) counts are not recoverable.
    }
}
