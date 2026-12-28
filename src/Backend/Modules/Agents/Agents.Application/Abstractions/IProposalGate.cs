using Agents.Application.Proposals;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Abstractions;

/// <summary>
/// Porta que aceita ou recusa o JSON candidato de uma proposta.
/// O gate genérico recusa payload vazio; o schema de cada agente entra no roadmap dele.
/// </summary>
public interface IProposalGate
{
    /// <summary>
    /// Avalia o JSON candidato e devolve o documento aceito ou <c>Agents.ProposalInvalid</c>.
    /// </summary>
    /// <param name="payloadJson">JSON produzido pelo executor da corrida.</param>
    /// <param name="cancellationToken">Token de cancelamento da avaliação.</param>
    /// <returns>O documento aceito ou falha de contrato.</returns>
    Task<Result<ProposalDocument>> EvaluateAsync(string payloadJson, CancellationToken cancellationToken = default);
}
