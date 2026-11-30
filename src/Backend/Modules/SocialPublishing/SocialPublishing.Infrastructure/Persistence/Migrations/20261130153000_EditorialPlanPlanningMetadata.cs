using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SocialPublishing.Infrastructure.Persistence;

#nullable disable

namespace SocialPublishing.Infrastructure.Persistence.Migrations;

/// <summary>
/// Persiste origem e justificativa da materialização do plano editorial.
/// </summary>
[DbContext(typeof(SocialPublishingDbContext))]
[Migration("20261130153000_EditorialPlanPlanningMetadata")]
public partial class EditorialPlanPlanningMetadata : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "PlanningRationale",
            schema: "social",
            table: "EditorialPlanGenerations",
            type: "nvarchar(2000)",
            maxLength: 2000,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PlanningSource",
            schema: "social",
            table: "EditorialPlanGenerations",
            type: "nvarchar(32)",
            maxLength: 32,
            nullable: false,
            defaultValue: "Deterministic");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "PlanningRationale",
            schema: "social",
            table: "EditorialPlanGenerations");

        migrationBuilder.DropColumn(
            name: "PlanningSource",
            schema: "social",
            table: "EditorialPlanGenerations");
    }
}