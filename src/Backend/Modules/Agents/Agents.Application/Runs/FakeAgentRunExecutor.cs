using Agents.Application.Abstractions;
using Agents.Domain.Runs;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Runs;

/// <summary>
/// Agente falso da plataforma: conclui a corrida sem chamar modelo, crawl ou rede de anúncio.
/// </summary>
public sealed class FakeAgentRunExecutor : IAgentRunExecutor
{
    /// <inheritdoc />
    public Task<Result> ExecuteAsync(AgentRun run, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Result.Success());
    }
}
