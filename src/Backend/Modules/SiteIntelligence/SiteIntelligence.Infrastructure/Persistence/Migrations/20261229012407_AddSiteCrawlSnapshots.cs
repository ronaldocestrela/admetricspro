using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteIntelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSiteCrawlSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SiteCrawlSnapshots",
                schema: "siteintel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SeedUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    CapturedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PagesCrawled = table.Column<int>(type: "int", nullable: false),
                    ObjectKey = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    SourceKind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    SourceRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SiteCrawlSnapshots", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SiteCrawlSnapshots_WorkspaceId_CapturedAtUtc",
                schema: "siteintel",
                table: "SiteCrawlSnapshots",
                columns: new[] { "WorkspaceId", "CapturedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SiteCrawlSnapshots",
                schema: "siteintel");
        }
    }
}
