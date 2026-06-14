using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StreamCircle.App.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddGlobalSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GlobalSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    MaxImageBytes = table.Column<long>(type: "bigint", nullable: false),
                    MaxVideoBytes = table.Column<long>(type: "bigint", nullable: false),
                    AllowedFileTypesJson = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GlobalSettings", x => x.Id);
                });

            // Seed the singleton settings row with today's defaults (50MB images / 500MB videos
            // and the previously hardcoded MIME-type allow list), only if it doesn't exist yet.
            migrationBuilder.Sql("""
                INSERT INTO "GlobalSettings" ("Id", "MaxImageBytes", "MaxVideoBytes", "AllowedFileTypesJson")
                SELECT 1, 52428800, 524288000, '[{"Mime":"image/jpeg","Extension":".jpg","StreamType":"Image","ImageType":"Jpeg"},{"Mime":"image/jpg","Extension":".jpg","StreamType":"Image","ImageType":"Jpeg"},{"Mime":"image/png","Extension":".png","StreamType":"Image","ImageType":"Png"},{"Mime":"image/gif","Extension":".gif","StreamType":"Image","ImageType":"Gif"},{"Mime":"image/webp","Extension":".webp","StreamType":"Image","ImageType":"Webp"},{"Mime":"image/heic","Extension":".heic","StreamType":"Image","ImageType":"None"},{"Mime":"image/heif","Extension":".heif","StreamType":"Image","ImageType":"None"},{"Mime":"video/mp4","Extension":".mp4","StreamType":"Video","ImageType":"None"},{"Mime":"video/quicktime","Extension":".mov","StreamType":"Video","ImageType":"None"},{"Mime":"video/mpeg","Extension":".mpeg","StreamType":"Video","ImageType":"None"},{"Mime":"video/x-msvideo","Extension":".avi","StreamType":"Video","ImageType":"None"},{"Mime":"video/x-matroska","Extension":".mkv","StreamType":"Video","ImageType":"None"},{"Mime":"video/3gpp","Extension":".3gp","StreamType":"Video","ImageType":"None"},{"Mime":"video/3gpp2","Extension":".3g2","StreamType":"Video","ImageType":"None"},{"Mime":"video/x-m4v","Extension":".m4v","StreamType":"Video","ImageType":"None"},{"Mime":"video/mp4v-es","Extension":".mp4","StreamType":"Video","ImageType":"None"},{"Mime":"video/x-ms-wmv","Extension":".wmv","StreamType":"Video","ImageType":"None"},{"Mime":"image/jpeg","Extension":".jpeg","StreamType":"Image","ImageType":"Jpeg"}]'::jsonb
                WHERE NOT EXISTS (SELECT 1 FROM "GlobalSettings");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GlobalSettings");
        }
    }
}
