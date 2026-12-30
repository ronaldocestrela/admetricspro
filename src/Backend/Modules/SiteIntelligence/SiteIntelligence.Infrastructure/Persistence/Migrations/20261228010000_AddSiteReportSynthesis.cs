using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteIntelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSiteReportSynthesis : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Summary",
                schema: "siteintel",
                table: "SiteReports",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SynthesisLanguageTokens",
                schema: "siteintel",
                table: "SiteReports",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "WarningsJson",
                schema: "siteintel",
                table: "SiteReports",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.CreateTable(
                name: "SiteReportActions",
                schema: "siteintel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FindingCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Effort = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Impact = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    SiteReportId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SiteReportActions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SiteReportActions_SiteReports_SiteReportId",
                        column: x => x.SiteReportId,
                        principalSchema: "siteintel",
                        principalTable: "SiteReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SiteReportActions_SiteReportId",
                schema: "siteintel",
                table: "SiteReportActions",
                column: "SiteReportId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SiteReportActions",
                schema: "siteintel");

            migrationBuilder.DropColumn(
                name: "Summary",
                schema: "siteintel",
                table: "SiteReports");

            migrationBuilder.DropColumn(
                name: "SynthesisLanguageTokens",
                schema: "siteintel",
                table: "SiteReports");

            migrationBuilder.DropColumn(
                name: "WarningsJson",
                schema: "siteintel",
                table: "SiteReports");
        }
    }
}
