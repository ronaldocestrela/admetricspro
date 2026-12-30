using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SocialPublishing.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ContentIdeaPacks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ContentIdeaPackGenerations",
                schema: "social",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RangeStart = table.Column<DateOnly>(type: "date", nullable: false),
                    RangeEnd = table.Column<DateOnly>(type: "date", nullable: false),
                    TimeZoneId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PostsPerWeek = table.Column<int>(type: "int", nullable: false),
                    StrategyProposalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PackId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentIdeaPackGenerations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ContentIdeaPacks",
                schema: "social",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GenerationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StrategyProposalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RangeStart = table.Column<DateOnly>(type: "date", nullable: false),
                    RangeEnd = table.Column<DateOnly>(type: "date", nullable: false),
                    TimeZoneId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PostsPerWeek = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentIdeaPacks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ContentIdeas",
                schema: "social",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LocalDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Platform = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Format = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Pillar = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Hook = table.Column<string>(type: "nvarchar(280)", maxLength: 280, nullable: false),
                    Angle = table.Column<string>(type: "nvarchar(280)", maxLength: 280, nullable: false),
                    Cta = table.Column<string>(type: "nvarchar(280)", maxLength: 280, nullable: false),
                    StrategyProposalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StrategyCitation = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    VisualDirection = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Dropped = table.Column<bool>(type: "bit", nullable: false),
                    ScenesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SlidesJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentIdeas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContentIdeas_ContentIdeaPacks_PackId",
                        column: x => x.PackId,
                        principalSchema: "social",
                        principalTable: "ContentIdeaPacks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContentIdeaPackGenerations_RunId",
                schema: "social",
                table: "ContentIdeaPackGenerations",
                column: "RunId");

            migrationBuilder.CreateIndex(
                name: "IX_ContentIdeaPackGenerations_WorkspaceId",
                schema: "social",
                table: "ContentIdeaPackGenerations",
                column: "WorkspaceId");

            migrationBuilder.CreateIndex(
                name: "IX_ContentIdeaPacks_RunId",
                schema: "social",
                table: "ContentIdeaPacks",
                column: "RunId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContentIdeaPacks_WorkspaceId",
                schema: "social",
                table: "ContentIdeaPacks",
                column: "WorkspaceId");

            migrationBuilder.CreateIndex(
                name: "IX_ContentIdeas_PackId",
                schema: "social",
                table: "ContentIdeas",
                column: "PackId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContentIdeaPackGenerations",
                schema: "social");

            migrationBuilder.DropTable(
                name: "ContentIdeas",
                schema: "social");

            migrationBuilder.DropTable(
                name: "ContentIdeaPacks",
                schema: "social");
        }
    }
}
