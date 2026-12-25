using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agents.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddActiveAgentRunUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_AgentRuns_Workspace_Kind_Key_Active",
                schema: "agents",
                table: "AgentRuns",
                columns: new[] { "WorkspaceId", "Kind", "IdempotencyKey" },
                unique: true,
                filter: "[Status] IN (N'Queued', N'Running')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AgentRuns_Workspace_Kind_Key_Active",
                schema: "agents",
                table: "AgentRuns");
        }
    }
}
