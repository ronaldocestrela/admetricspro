using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteIntelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSiteReportPdfObjectKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PdfObjectKey",
                schema: "siteintel",
                table: "SiteReports",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PdfObjectKey",
                schema: "siteintel",
                table: "SiteReports");
        }
    }
}
