using Agents.Domain.Runs;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Abstractions;

/// <summary>
/// Resolve o gate de proposta registrado para um <see cref="AgentKind"/>.
/// </summary>
public interface IProposalGateRegistry
{
    /// <summary>
    /// Obtém o gate do kind informado.
    /// </summary>
    /// <param name="kind">Tipo de agente da corrida.</param>
    /// <returns>O gate registrado ou <c>Agents.ProposalInvalid</c> quando o kind não tem gate.</returns>
    Result<IProposalGate> Resolve(AgentKind kind);
}
