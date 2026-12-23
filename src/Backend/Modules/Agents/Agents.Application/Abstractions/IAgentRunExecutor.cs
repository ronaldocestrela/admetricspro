using Agents.Application.Runs;
using Agents.Domain.Runs;

namespace Agents.Application.Abstractions;

/// <summary>
/// Porta que executa o trabalho de uma corrida já marcada como <c>Running</c>.
/// Nesta fase a implementação é o agente falso; os roadmaps seguintes despacham por <c>AgentKind</c>.
/// </summary>
public interface IAgentRunExecutor
{
    /// <summary>
    /// Executa a corrida e devolve o JSON candidato, se o provedor foi chamado e o uso reportado.
    /// </summary>
    /// <param name="run">Execução já persistida, em <c>Running</c>.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Resultado da execução, sem prompt.</returns>
    Task<AgentRunExecutionOutcome> ExecuteAsync(AgentRun run, CancellationToken cancellationToken = default);
}
