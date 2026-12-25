using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agents.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCurrentApprovedProposalUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                ;WITH ranked AS (
                    SELECT Id,
                           ROW_NUMBER() OVER (
                               PARTITION BY WorkspaceId, Kind
                               ORDER BY Version DESC, Id DESC) AS rn
                    FROM agents.AgentProposals
                    WHERE Status = N'Approved'
                )
                UPDATE proposal
                SET Status = N'Superseded'
                FROM agents.AgentProposals AS proposal
                INNER JOIN ranked ON ranked.Id = proposal.Id
                WHERE ranked.rn > 1;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_AgentProposals_Workspace_Kind_Approved",
                schema: "agents",
                table: "AgentProposals",
                columns: new[] { "WorkspaceId", "Kind" },
                unique: true,
                filter: "[Status] = N'Approved'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AgentProposals_Workspace_Kind_Approved",
                schema: "agents",
                table: "AgentProposals");
        }
    }
}
