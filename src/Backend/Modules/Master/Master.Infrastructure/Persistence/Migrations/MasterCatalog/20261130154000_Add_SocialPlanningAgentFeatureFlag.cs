using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Master.Domain.FeatureFlags;

#nullable disable

namespace Master.Infrastructure.Persistence.Migrations.MasterCatalog;

/// <inheritdoc />
public partial class Add_SocialPlanningAgentFeatureFlag : Migration
{
    private static readonly Guid FlagId = new("b0000001-0000-0000-0000-000000000009");

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        var seedTime = new DateTime(2026, 11, 30, 15, 40, 0, DateTimeKind.Utc);

        migrationBuilder.InsertData(
            table: "FeatureFlags",
            columns:
            [
                "Id", "Key", "Name", "Description", "IsEnabled", "IsKillSwitch", "TargetingType",
                "RolloutPercentage", "TargetTenantIds", "CreatedBy", "CreatedAtUtc", "UpdatedAtUtc",
            ],
            values:
            [
                FlagId,
                MasterCatalogFeatureFlagKeys.SocialPlanningAgent,
                "Agente de Planejamento Editorial",
                "Habilita proposta de cronograma orgânico via agente de IA (fallback no planner determinístico).",
                false,
                false,
                "Global",
                0,
                "[]",
                "system@admetricspro.com",
                seedTime,
                seedTime,
            ]);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            table: "FeatureFlags",
            keyColumn: "Id",
            keyValue: FlagId);
    }
}