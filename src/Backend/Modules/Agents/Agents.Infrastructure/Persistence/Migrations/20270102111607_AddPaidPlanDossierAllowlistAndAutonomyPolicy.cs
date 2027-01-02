using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agents.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPaidPlanDossierAllowlistAndAutonomyPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DestinationHostAllowlistJson",
                schema: "agents",
                table: "ClientDossiers",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.CreateTable(
                name: "PaidAutonomyPolicies",
                schema: "agents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Mode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    BudgetFloorPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaidAutonomyPolicies", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaidAutonomyPolicies_Workspace",
                schema: "agents",
                table: "PaidAutonomyPolicies",
                column: "WorkspaceId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PaidAutonomyPolicies",
                schema: "agents");

            migrationBuilder.DropColumn(
                name: "DestinationHostAllowlistJson",
                schema: "agents",
                table: "ClientDossiers");
        }
    }
}
