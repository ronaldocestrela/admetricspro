using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Planning;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Application.Planning.Agent;

/// <summary>
/// Post recente resumido para contexto do agente de planejamento.
/// </summary>
/// <param name="LocalDate">Data civil do agendamento.</param>
/// <param name="Pillar">Pilar editorial.</param>
/// <param name="Platform">Rede.</param>
/// <param name="Format">Formato.</param>
/// <param name="Status">Status atual do post.</param>
public sealed record EditorialPlanningRecentPostDto(
    DateOnly LocalDate,
    ContentPillar Pillar,
    OrganicPlatform Platform,
    OrganicPostFormat Format,
    OrganicPostStatus Status);

/// <summary>
/// Dossiê consolidado enviado ao agente de planejamento editorial.
/// </summary>
/// <param name="WorkspaceId">Workspace alvo.</param>
/// <param name="BrandVoice">DNA de marca.</param>
/// <param name="RangeStart">Início do plano.</param>
/// <param name="RangeEnd">Fim do plano.</param>
/// <param name="TimeZoneId">Fuso IANA.</param>
/// <param name="PostsPerWeek">Posts por semana.</param>
/// <param name="Seed">Semente do plano.</param>
/// <param name="ConnectedPlatforms">Redes com conexão ativa.</param>
/// <param name="RecentPosts">Posts recentes no workspace.</param>
public sealed record EditorialPlanningDossier(
    Guid WorkspaceId,
    BrandVoiceProfile BrandVoice,
    DateOnly RangeStart,
    DateOnly RangeEnd,
    string TimeZoneId,
    int PostsPerWeek,
    int Seed,
    IReadOnlyList<OrganicPlatform> ConnectedPlatforms,
    IReadOnlyList<EditorialPlanningRecentPostDto> RecentPosts);