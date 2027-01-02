using Agents.Domain;
using Agents.Domain.Paid;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Paid;

/// <summary>
/// Porta que confirma se o criativo citado existe no workspace. O host resolve post orgânico e Creative Hub.
/// </summary>
public interface IPaidCreativeResolver
{
    /// <summary>
    /// Resolve o criativo. Id inexistente, post sem mídia ou de outro workspace devolve falha.
    /// </summary>
    /// <param name="workspaceId">Workspace do plano.</param>
    /// <param name="creative">Referência citada pelo anúncio.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sucesso ou <see cref="PaidErrors.PlanInvalid"/>.</returns>
    Task<Result> ResolveAsync(
        Guid workspaceId,
        PaidCreativeReference creative,
        CancellationToken cancellationToken = default);
}
