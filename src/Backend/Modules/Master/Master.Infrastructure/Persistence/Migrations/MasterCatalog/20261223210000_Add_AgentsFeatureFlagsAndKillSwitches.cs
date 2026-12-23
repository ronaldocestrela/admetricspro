using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Master.Domain.FeatureFlags;

#nullable disable

namespace Master.Infrastructure.Persistence.Migrations.MasterCatalog;

/// <inheritdoc />
public partial class Add_AgentsFeatureFlagsAndKillSwitches : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        var seedTime = new DateTime(2026, 12, 23, 21, 0, 0, DateTimeKind.Utc);

        InsertFlag(migrationBuilder, "b0000003-0000-0000-0000-000000000001", MasterCatalogFeatureFlagKeys.AgentsStudio, "Estúdio de agentes", "Habilita a plataforma de agentes para o tenant.", false, false, 0, seedTime);
        InsertFlag(migrationBuilder, "b0000003-0000-0000-0000-000000000002", MasterCatalogFeatureFlagKeys.AgentsSeo, "Agente de SEO", "Habilita o analista de SEO.", false, false, 0, seedTime);
        InsertFlag(migrationBuilder, "b0000003-0000-0000-0000-000000000003", MasterCatalogFeatureFlagKeys.AgentsGeo, "Agente de GEO", "Habilita o analista de GEO.", false, false, 0, seedTime);
        InsertFlag(migrationBuilder, "b0000003-0000-0000-0000-000000000004", MasterCatalogFeatureFlagKeys.AgentsStrategist, "Agente estrategista", "Habilita o estrategista digital.", false, false, 0, seedTime);
        InsertFlag(migrationBuilder, "b0000003-0000-0000-0000-000000000005", MasterCatalogFeatureFlagKeys.AgentsSocialIdeation, "Agente de ideação social", "Habilita a ideação de conteúdo orgânico.", false, false, 0, seedTime);
        InsertFlag(migrationBuilder, "b0000003-0000-0000-0000-000000000006", MasterCatalogFeatureFlagKeys.AgentsSocialImage, "Agente de imagem", "Habilita a geração de imagem.", false, false, 0, seedTime);
        InsertFlag(migrationBuilder, "b0000003-0000-0000-0000-000000000007", MasterCatalogFeatureFlagKeys.AgentsSocialVideo, "Agente de vídeo", "Habilita a geração de vídeo.", false, false, 0, seedTime);
        InsertFlag(migrationBuilder, "b0000003-0000-0000-0000-000000000008", MasterCatalogFeatureFlagKeys.AgentsPaidMeta, "Agente Meta Ads", "Habilita o especialista de mídia paga Meta.", false, false, 0, seedTime);
        InsertFlag(migrationBuilder, "b0000003-0000-0000-0000-000000000009", MasterCatalogFeatureFlagKeys.AgentsPaidGoogle, "Agente Google Ads", "Habilita o especialista de mídia paga Google.", false, false, 0, seedTime);
        InsertFlag(migrationBuilder, "b0000003-0000-0000-0000-00000000000a", MasterCatalogFeatureFlagKeys.AgentsPaidTikTok, "Agente TikTok Ads", "Habilita o especialista de mídia paga TikTok.", false, false, 0, seedTime);
        InsertFlag(migrationBuilder, "b0000003-0000-0000-0000-00000000000b", MasterCatalogFeatureFlagKeys.AgentsPaidBing, "Agente Microsoft Ads", "Habilita o especialista de Microsoft Advertising.", false, false, 0, seedTime);
        InsertFlag(migrationBuilder, "b0000003-0000-0000-0000-00000000000c", MasterCatalogFeatureFlagKeys.AgentsPaidAutoApply, "Auto-apply de mídia paga", "Habilita ação automática de pausa ou redução de orçamento. Não bloqueia o enqueue.", false, false, 0, seedTime);
        InsertFlag(migrationBuilder, "b0000004-0000-0000-0000-000000000001", MasterCatalogFeatureFlagKeys.AgentsDispatch, "Kill Switch — Dispatch de agentes", "Congela o dispatch das corridas de agentes.", false, true, 100, seedTime);
        InsertFlag(migrationBuilder, "b0000004-0000-0000-0000-000000000002", MasterCatalogFeatureFlagKeys.AgentsPaidMutations, "Kill Switch — Mutações pagas dos agentes", "Impede escrita em Integrations pelos agentes. A recomendação ainda pode ser gerada.", false, true, 100, seedTime);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        string[] ids =
        [
            "b0000003-0000-0000-0000-000000000001",
            "b0000003-0000-0000-0000-000000000002",
            "b0000003-0000-0000-0000-000000000003",
            "b0000003-0000-0000-0000-000000000004",
            "b0000003-0000-0000-0000-000000000005",
            "b0000003-0000-0000-0000-000000000006",
            "b0000003-0000-0000-0000-000000000007",
            "b0000003-0000-0000-0000-000000000008",
            "b0000003-0000-0000-0000-000000000009",
            "b0000003-0000-0000-0000-00000000000a",
            "b0000003-0000-0000-0000-00000000000b",
            "b0000003-0000-0000-0000-00000000000c",
            "b0000004-0000-0000-0000-000000000001",
            "b0000004-0000-0000-0000-000000000002",
        ];

        foreach (var id in ids)
        {
            migrationBuilder.DeleteData(
                table: "FeatureFlags",
                keyColumn: "Id",
                keyValue: new Guid(id));
        }
    }

    private static void InsertFlag(
        MigrationBuilder migrationBuilder,
        string id,
        string key,
        string name,
        string description,
        bool isEnabled,
        bool isKillSwitch,
        int rolloutPercentage,
        DateTime seedTime)
    {
        migrationBuilder.InsertData(
            table: "FeatureFlags",
            columns:
            [
                "Id", "Key", "Name", "Description", "IsEnabled", "IsKillSwitch", "TargetingType",
                "RolloutPercentage", "TargetTenantIds", "CreatedBy", "CreatedAtUtc", "UpdatedAtUtc",
            ],
            values:
            [
                new Guid(id),
                key,
                name,
                description,
                isEnabled,
                isKillSwitch,
                "Global",
                rolloutPercentage,
                "[]",
                "system@admetricspro.com",
                seedTime,
                seedTime,
            ]);
    }
}
