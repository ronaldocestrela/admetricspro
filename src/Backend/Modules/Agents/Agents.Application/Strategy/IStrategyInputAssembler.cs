using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Strategy;

/// <summary>
/// Monta o pacote de entrada do estrategista. O host copia DTOs; o builder não vê repositório alheio.
/// </summary>
public interface IStrategyInputAssembler
{
    /// <summary>
    /// Lê as fontes do workspace e devolve o pacote. Sem dossiê: <c>Agents.DossierNotFound</c>.
    /// </summary>
    /// <param name="workspaceId">Workspace da corrida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O pacote ou falha de negócio.</returns>
    Task<Result<StrategyInputPackage>> AssembleAsync(Guid workspaceId, CancellationToken cancellationToken = default);
}
