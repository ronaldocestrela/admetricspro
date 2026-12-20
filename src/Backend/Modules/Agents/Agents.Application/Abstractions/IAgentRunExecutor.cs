using Agents.Domain.Runs;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Abstractions;

/// <summary>
/// Porta que executa o trabalho de uma corrida já marcada como <c>Running</c>.
/// Nesta fase a implementação é o agente falso; os roadmaps seguintes despacham por <c>AgentKind</c>.
/// </summary>
public interface IAgentRunExecutor
{
    /// <summary>
    /// Executa a corrida e devolve o JSON candidato da proposta, ou falha de negócio ou transitória.
    /// </summary>
    /// <param name="run">Execução já persistida, em <c>Running</c>.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>JSON candidato, falha permanente ou <see cref="ITransientIntegrationFailure"/>.</returns>
    Task<Result<string>> ExecuteAsync(AgentRun run, CancellationToken cancellationToken = default);
}
