using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteIntelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSiteReportSpeedSection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "Cls",
                schema: "siteintel",
                table: "SiteReports",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "InpMilliseconds",
                schema: "siteintel",
                table: "SiteReports",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "LcpMilliseconds",
                schema: "siteintel",
                table: "SiteReports",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SpeedReason",
                schema: "siteintel",
                table: "SiteReports",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "MissingApiKey");

            migrationBuilder.AddColumn<string>(
                name: "SpeedStatus",
                schema: "siteintel",
                table: "SiteReports",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "NotMeasured");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Cls",
                schema: "siteintel",
                table: "SiteReports");

            migrationBuilder.DropColumn(
                name: "InpMilliseconds",
                schema: "siteintel",
                table: "SiteReports");

            migrationBuilder.DropColumn(
                name: "LcpMilliseconds",
                schema: "siteintel",
                table: "SiteReports");

            migrationBuilder.DropColumn(
                name: "SpeedReason",
                schema: "siteintel",
                table: "SiteReports");

            migrationBuilder.DropColumn(
                name: "SpeedStatus",
                schema: "siteintel",
                table: "SiteReports");
        }
    }
}
