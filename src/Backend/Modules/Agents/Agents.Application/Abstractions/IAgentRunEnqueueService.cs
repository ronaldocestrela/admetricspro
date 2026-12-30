using Agents.Application.Runs.Commands.EnqueueAgentRun;
using Agents.Application.Runs.DTOs;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Abstractions;

/// <summary>
/// Enfileira uma corrida com dossiê, flags, cota e outbox. Usado pelo handler HTTP e pela agenda mensal.
/// </summary>
public interface IAgentRunEnqueueService
{
    /// <summary>
    /// Enfileira a corrida ou devolve a já ativa ou sucedida da mesma chave.
    /// </summary>
    /// <param name="request">Workspace, kind, hash e tetos mensais.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Snapshot da corrida ou falha de negócio.</returns>
    Task<Result<EnqueueAgentRunDto>> EnqueueAsync(
        EnqueueAgentRunCommand request,
        CancellationToken cancellationToken = default);
}
