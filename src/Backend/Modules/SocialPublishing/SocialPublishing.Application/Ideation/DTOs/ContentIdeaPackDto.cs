using SocialPublishing.Domain.Ideation;

namespace SocialPublishing.Application.Ideation.DTOs;

/// <summary>
/// Pacote de ideias devolvido pela API de leitura.
/// </summary>
/// <param name="Id">Identificador do pacote.</param>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="RunId">Corrida de origem.</param>
/// <param name="StrategyProposalId">Estratégia vigente citada.</param>
/// <param name="RangeStart">Início inclusivo.</param>
/// <param name="RangeEnd">Fim inclusivo.</param>
/// <param name="TimeZoneId">Fuso IANA.</param>
/// <param name="PostsPerWeek">Teto semanal.</param>
/// <param name="Status">Status do pacote.</param>
/// <param name="Ideas">Ideias do pacote.</param>
/// <param name="CreatedPostIds">Posts criados na materialização, quando houver snapshot.</param>
/// <param name="FailedSlots">Ideias que falharam na última materialização.</param>
public sealed record ContentIdeaPackDto(
    Guid Id,
    Guid WorkspaceId,
    Guid RunId,
    Guid StrategyProposalId,
    DateOnly RangeStart,
    DateOnly RangeEnd,
    string TimeZoneId,
    int PostsPerWeek,
    ContentIdeaPackStatus Status,
    IReadOnlyList<ContentIdeaDto> Ideas,
    IReadOnlyList<Guid>? CreatedPostIds = null,
    IReadOnlyList<FailedIdeaSlotDto>? FailedSlots = null);
