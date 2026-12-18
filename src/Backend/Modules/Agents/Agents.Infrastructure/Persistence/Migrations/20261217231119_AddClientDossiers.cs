using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agents.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddClientDossiers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ClientDossiers",
                schema: "agents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiteUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    Offer = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Icp = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    MonthlyMediaBudget = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Country = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    City = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    CompetitorsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DisallowedClaimsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ForbiddenTermsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ChannelsJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClientDossiers", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClientDossiers_Workspace_Current",
                schema: "agents",
                table: "ClientDossiers",
                column: "WorkspaceId",
                unique: true,
                filter: "[Status] = N'Current'");

            migrationBuilder.CreateIndex(
                name: "IX_ClientDossiers_WorkspaceId_Version",
                schema: "agents",
                table: "ClientDossiers",
                columns: new[] { "WorkspaceId", "Version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClientDossiers",
                schema: "agents");
        }
    }
}
