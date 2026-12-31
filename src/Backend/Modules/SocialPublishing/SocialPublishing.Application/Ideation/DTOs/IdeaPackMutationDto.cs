using SocialPublishing.Domain.Ideation;

namespace SocialPublishing.Application.Ideation.DTOs;

/// <summary>
/// Resultado de mutação do pacote de ideias.
/// </summary>
/// <param name="PackId">Identificador do pacote.</param>
/// <param name="Status">Status após a operação.</param>
public sealed record IdeaPackMutationDto(Guid PackId, ContentIdeaPackStatus Status);

/// <summary>
/// Resultado do envio do pacote ao cliente.
/// </summary>
/// <param name="PackId">Identificador do pacote.</param>
/// <param name="Status">Status após o envio.</param>
/// <param name="PlainToken">Token em claro, somente quando um link novo foi emitido.</param>
/// <param name="ExpiresAtUtc">Expiração do link, quando um token novo foi emitido.</param>
/// <param name="RelativePath">Caminho relativo do portal, quando um token novo foi emitido.</param>
public sealed record IdeaPackSubmittedDto(
    Guid PackId,
    ContentIdeaPackStatus Status,
    string? PlainToken,
    DateTime? ExpiresAtUtc,
    string? RelativePath);

/// <summary>
/// Resultado da materialização de um pacote aprovado.
/// </summary>
/// <param name="PackId">Identificador do pacote.</param>
/// <param name="CreatedPostIds">Posts criados em Draft.</param>
/// <param name="FailedIdeas">Ideias que não viraram post.</param>
public sealed record MaterializedIdeaPackDto(
    Guid PackId,
    IReadOnlyList<Guid> CreatedPostIds,
    IReadOnlyList<FailedIdeaSlotDto> FailedIdeas);

/// <summary>
/// Ideia que falhou na materialização.
/// </summary>
/// <param name="IdeaId">Identificador da ideia.</param>
/// <param name="LocalDate">Data civil.</param>
/// <param name="ErrorCode">Código estável.</param>
/// <param name="ErrorDescription">Descrição legível.</param>
public sealed record FailedIdeaSlotDto(
    Guid IdeaId,
    DateOnly LocalDate,
    string ErrorCode,
    string ErrorDescription);
