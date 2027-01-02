using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SocialPublishing.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class IdeaPackApprovalAndMaterialization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "IdeaId",
                schema: "social",
                table: "OrganicPosts",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClientApprovalComment",
                schema: "social",
                table: "ContentIdeaPacks",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ContentIdeaPackMaterializations",
                schema: "social",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedPostIdsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    FailedIdeasJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentIdeaPackMaterializations", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrganicPosts_IdeaId",
                schema: "social",
                table: "OrganicPosts",
                column: "IdeaId",
                unique: true,
                filter: "[IdeaId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ContentIdeaPackMaterializations_PackId",
                schema: "social",
                table: "ContentIdeaPackMaterializations",
                column: "PackId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContentIdeaPackMaterializations",
                schema: "social");

            migrationBuilder.DropIndex(
                name: "IX_OrganicPosts_IdeaId",
                schema: "social",
                table: "OrganicPosts");

            migrationBuilder.DropColumn(
                name: "IdeaId",
                schema: "social",
                table: "OrganicPosts");

            migrationBuilder.DropColumn(
                name: "ClientApprovalComment",
                schema: "social",
                table: "ContentIdeaPacks");
        }
    }
}
