using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agents.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddAgentUsageLedger : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AgentUsageMonths",
            schema: "agents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PeriodYear = table.Column<int>(type: "int", nullable: false),
                PeriodMonth = table.Column<int>(type: "int", nullable: false),
                Class = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ReservedUnits = table.Column<int>(type: "int", nullable: false),
                ConsumedUnits = table.Column<int>(type: "int", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentUsageMonths", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AgentUsageReservations",
            schema: "agents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Class = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ReservedUnits = table.Column<int>(type: "int", nullable: false),
                SettledUnits = table.Column<int>(type: "int", nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                PeriodYear = table.Column<int>(type: "int", nullable: false),
                PeriodMonth = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentUsageReservations", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AgentUsageMonths_Period_Class",
            schema: "agents",
            table: "AgentUsageMonths",
            columns: new[] { "PeriodYear", "PeriodMonth", "Class" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AgentUsageReservations_Run_Class",
            schema: "agents",
            table: "AgentUsageReservations",
            columns: new[] { "RunId", "Class" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AgentUsageReservations",
            schema: "agents");

        migrationBuilder.DropTable(
            name: "AgentUsageMonths",
            schema: "agents");
    }
}
