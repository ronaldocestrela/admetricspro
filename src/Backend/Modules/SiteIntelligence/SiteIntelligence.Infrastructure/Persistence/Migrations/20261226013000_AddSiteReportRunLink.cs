using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteIntelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSiteReportRunLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RunId",
                schema: "siteintel",
                table: "SiteReports",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "siteintel",
                table: "SiteReports",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Recorded");

            migrationBuilder.CreateIndex(
                name: "IX_SiteReports_RunId",
                schema: "siteintel",
                table: "SiteReports",
                column: "RunId",
                unique: true,
                filter: "[RunId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SiteReports_RunId",
                schema: "siteintel",
                table: "SiteReports");

            migrationBuilder.DropColumn(
                name: "RunId",
                schema: "siteintel",
                table: "SiteReports");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "siteintel",
                table: "SiteReports");
        }
    }
}
