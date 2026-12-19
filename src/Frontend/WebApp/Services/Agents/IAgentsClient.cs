using Agents.Domain.Dossiers;
using Agents.Application.Dossiers.DTOs;
using BuildingBlocks.Domain.Primitives;

namespace WebApp.Services.Agents;

/// <summary>
/// Cliente HTTP do módulo Agents. Nesta fase lê e grava o dossiê vigente do workspace.
/// </summary>
public interface IAgentsClient
{
    /// <summary>
    /// Lê a revisão vigente do dossiê.
    /// </summary>
    /// <param name="workspaceId">Workspace dono do briefing.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O dossiê vigente ou falha semântica, inclusive <c>Agents.DossierNotFound</c>.</returns>
    Task<Result<ClientDossierDto>> GetClientDossierAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Grava uma revisão nova do dossiê. Não envia identificador, versão nem status.
    /// </summary>
    /// <param name="workspaceId">Workspace dono do briefing.</param>
    /// <param name="siteUrl">URL absoluta https do site.</param>
    /// <param name="offer">Oferta do cliente.</param>
    /// <param name="icp">ICP do cliente.</param>
    /// <param name="monthlyMediaBudget">Orçamento mensal de mídia. Zero é válido.</param>
    /// <param name="channels">Canais autorizados, na ordem informada. Lista vazia é válida.</param>
    /// <param name="country">País da praça.</param>
    /// <param name="city">Cidade da praça, ou nulo.</param>
    /// <param name="forbiddenTerms">Termos proibidos extras.</param>
    /// <param name="competitors">Concorrentes nomeados no briefing.</param>
    /// <param name="disallowedClaims">Promessas que não podem ser feitas.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A revisão vigente depois da gravação, ou falha semântica.</returns>
    Task<Result<ClientDossierDto>> UpsertClientDossierAsync(
        Guid workspaceId,
        string? siteUrl,
        string? offer,
        string? icp,
        decimal monthlyMediaBudget,
        IReadOnlyList<AcquisitionChannel> channels,
        string? country,
        string? city,
        IReadOnlyList<string> forbiddenTerms,
        IReadOnlyList<string> competitors,
        IReadOnlyList<string> disallowedClaims,
        CancellationToken cancellationToken = default);
}
