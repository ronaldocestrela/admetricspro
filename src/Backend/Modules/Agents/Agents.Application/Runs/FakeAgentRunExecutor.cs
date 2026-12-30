using Agents.Application.Abstractions;
using Agents.Domain.Runs;
using Agents.Domain.Usage;

namespace Agents.Application.Runs;

/// <summary>
/// Agente falso da plataforma: devolve o JSON mínimo aceito pelo gate, sem chamar modelo, crawl ou rede de anúncio.
/// </summary>
public sealed class FakeAgentRunExecutor : IAgentRunExecutor
{
    /// <summary>
    /// Objeto JSON mínimo aceito pelo gate genérico.
    /// </summary>
    public const string MinimumPayloadJson = """{"schema":"agents.fake.v1"}""";

    /// <inheritdoc />
    public Task<AgentRunExecutionOutcome> ExecuteAsync(AgentRun run, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(AgentRunExecutionOutcome.Success(
            MinimumPayloadJson,
            providerCalled: true,
            AgentUsageReservationTable.ReportFor(run.Kind)));
    }

    /// <inheritdoc />
    public Task CompensateAsync(AgentRun run, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }
}
