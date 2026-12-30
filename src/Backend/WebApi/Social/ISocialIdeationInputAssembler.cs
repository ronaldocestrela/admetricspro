using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Ideation;
using SocialPublishing.Domain.Ideation;

namespace WebApi.Social;

/// <summary>
/// Monta o dossiê de ideação no host, sem o SocialPublishing referenciar Agents.
/// </summary>
public interface ISocialIdeationInputAssembler
{
    /// <summary>
    /// Lê estratégia vigente, Brand Voice, dossiê e redes conectadas.
    /// </summary>
    /// <param name="generation">Pedido com intervalo e estratégia.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Dossiê ou falha de negócio.</returns>
    Task<Result<SocialIdeationDossier>> AssembleAsync(
        ContentIdeaPackGeneration generation,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lê a estratégia vigente do workspace, sem RBAC de usuário.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Identificador da proposta vigente ou <c>Social.StrategyRequired</c>.</returns>
    Task<Result<Guid>> GetCurrentStrategyProposalIdAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default);
}
