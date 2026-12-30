using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteIntelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initial_SiteIntelSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "siteintel");

            migrationBuilder.CreateTable(
                name: "SiteReports",
                schema: "siteintel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    PagesCrawled = table.Column<int>(type: "int", nullable: false),
                    CrawlRan = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SiteReports", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SiteFindings",
                schema: "siteintel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Severity = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Url = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    Evidence = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Recommendation = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SiteReportId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SiteFindings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SiteFindings_SiteReports_SiteReportId",
                        column: x => x.SiteReportId,
                        principalSchema: "siteintel",
                        principalTable: "SiteReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SiteFindings_SiteReportId",
                schema: "siteintel",
                table: "SiteFindings",
                column: "SiteReportId");

            migrationBuilder.CreateIndex(
                name: "IX_SiteReports_WorkspaceId_Kind",
                schema: "siteintel",
                table: "SiteReports",
                columns: new[] { "WorkspaceId", "Kind" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SiteFindings",
                schema: "siteintel");

            migrationBuilder.DropTable(
                name: "SiteReports",
                schema: "siteintel");
        }
    }
}
