using Agents.Application.Runs;
using Agents.Domain.Runs;

namespace Agents.Application.Abstractions;

/// <summary>
/// Porta que executa o trabalho de uma corrida já marcada como <c>Running</c>.
/// O host despacha por <c>AgentKind</c>; kinds ainda sem agente real usam o executor falso.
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

    /// <summary>
    /// Desfaz o efeito colateral da execução quando a proposta não é materializada.
    /// Falha desta compensação não substitui o erro de negócio já apurado.
    /// </summary>
    /// <param name="run">Execução cuja proposta não foi gravada.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task CompensateAsync(AgentRun run, CancellationToken cancellationToken = default);
}
