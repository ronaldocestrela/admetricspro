using SocialPublishing.Application.Ideation;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Application.Approvals.DTOs;

/// <summary>
/// Ideia visível no portal público, sem custo, modelo ou prompt.
/// </summary>
/// <param name="Id">Identificador da ideia.</param>
/// <param name="LocalDate">Data civil.</param>
/// <param name="Platform">Rede.</param>
/// <param name="Format">Formato.</param>
/// <param name="Pillar">Pilar.</param>
/// <param name="Hook">Gancho.</param>
/// <param name="Angle">Ângulo.</param>
/// <param name="Cta">CTA.</param>
/// <param name="VisualDirection">Direção visual.</param>
/// <param name="Scenes">Cenas do roteiro.</param>
/// <param name="Slides">Slides do carrossel.</param>
public sealed record PublicIdeaDto(
    Guid Id,
    DateOnly LocalDate,
    OrganicPlatform Platform,
    OrganicPostFormat Format,
    ContentPillar Pillar,
    string Hook,
    string Angle,
    string Cta,
    string? VisualDirection,
    IReadOnlyList<ContentIdeaScene> Scenes,
    IReadOnlyList<ContentIdeaSlide> Slides);

/// <summary>
/// Pacote pendente no quadro público.
/// </summary>
/// <param name="Id">Identificador do pacote.</param>
/// <param name="RangeStart">Início do intervalo.</param>
/// <param name="RangeEnd">Fim do intervalo.</param>
/// <param name="Ideas">Ideias não dropadas.</param>
public sealed record PublicIdeaPackDto(
    Guid Id,
    DateOnly RangeStart,
    DateOnly RangeEnd,
    IReadOnlyList<PublicIdeaDto> Ideas);

/// <summary>
/// Decisão pública sobre um pacote de ideias.
/// </summary>
/// <param name="Decision">Aprovar, recusar ou pedir ajuste.</param>
/// <param name="Comment">Comentário obrigatório em recusa e ajuste.</param>
public sealed record PublicIdeaPackDecisionRequest(
    IdeaPackDecision Decision,
    string? Comment);
