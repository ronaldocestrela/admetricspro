using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Application.Ideation.DTOs;

/// <summary>
/// Ideia exposta na leitura do pacote, sem prompt e sem nome de modelo.
/// </summary>
/// <param name="Id">Identificador da ideia.</param>
/// <param name="LocalDate">Data civil.</param>
/// <param name="Platform">Rede.</param>
/// <param name="Format">Formato.</param>
/// <param name="Pillar">Pilar.</param>
/// <param name="Hook">Gancho.</param>
/// <param name="Angle">Ângulo.</param>
/// <param name="Cta">CTA.</param>
/// <param name="StrategyProposalId">Estratégia citada.</param>
/// <param name="StrategyCitation">Chave de citação.</param>
/// <param name="VisualDirection">Direção visual, quando houver.</param>
/// <param name="Scenes">Cenas do roteiro.</param>
/// <param name="Slides">Slides do carrossel.</param>
/// <param name="Dropped">Se a ideia foi dropada na revisão.</param>
public sealed record ContentIdeaDto(
    Guid Id,
    DateOnly LocalDate,
    OrganicPlatform Platform,
    OrganicPostFormat Format,
    ContentPillar Pillar,
    string Hook,
    string Angle,
    string Cta,
    Guid StrategyProposalId,
    string StrategyCitation,
    string? VisualDirection,
    IReadOnlyList<ContentIdeaScene> Scenes,
    IReadOnlyList<ContentIdeaSlide> Slides,
    bool Dropped);
