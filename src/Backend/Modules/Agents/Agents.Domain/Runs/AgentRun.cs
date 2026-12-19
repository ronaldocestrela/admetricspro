using Agents.Domain;
using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain.Runs;

/// <summary>
/// Execução de um agente, da fila até a conclusão, sem efeito externo.
/// </summary>
public sealed class AgentRun : AggregateRoot<Guid>
{
    private AgentRun(
        Guid id,
        Guid workspaceId,
        AgentKind kind,
        string idempotencyKey,
        Guid correlationId,
        AgentRunStatus status,
        int attempt,
        DateTime queuedAtUtc)
        : base(id)
    {
        WorkspaceId = workspaceId;
        Kind = kind;
        IdempotencyKey = idempotencyKey;
        CorrelationId = correlationId;
        Status = status;
        Attempt = attempt;
        QueuedAtUtc = queuedAtUtc;
    }

    private AgentRun()
        : base(Guid.Empty)
    {
        IdempotencyKey = string.Empty;
        QueuedAtUtc = DateTime.UtcNow;
    }

    /// <summary>
    /// Obtém o identificador do workspace.
    /// </summary>
    public Guid WorkspaceId { get; private set; }

    /// <summary>
    /// Obtém o tipo de agente desta execução.
    /// </summary>
    public AgentKind Kind { get; private set; }

    /// <summary>
    /// Obtém a chave idempotente informada pelo chamador, sem interpretação.
    /// </summary>
    public string IdempotencyKey { get; private set; }

    /// <summary>
    /// Obtém o identificador de correlação da execução.
    /// </summary>
    public Guid CorrelationId { get; private set; }

    /// <summary>
    /// Obtém o status atual.
    /// </summary>
    public AgentRunStatus Status { get; private set; }

    /// <summary>
    /// Obtém o número da tentativa. A fila inicial grava 1.
    /// </summary>
    public int Attempt { get; private set; }

    /// <summary>
    /// Obtém o código estável gravado na falha, ou nulo enquanto não houver falha.
    /// </summary>
    public string? FailureCode { get; private set; }

    /// <summary>
    /// Obtém a descrição gravada na falha, ou nulo enquanto não houver falha.
    /// </summary>
    public string? FailureDescription { get; private set; }

    /// <summary>
    /// Obtém o instante UTC em que a execução entrou na fila.
    /// </summary>
    public DateTime QueuedAtUtc { get; private set; }

    /// <summary>
    /// Enfileira uma execução em <see cref="AgentRunStatus.Queued"/>.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="kind">Tipo de agente.</param>
    /// <param name="idempotencyKey">Chave idempotente opaca.</param>
    /// <param name="correlationId">Correlação da execução.</param>
    /// <param name="attempt">Número da tentativa. A primeira é 1. Menor que 1 devolve <see cref="Agents.Domain.AgentsErrors.InvalidTransition"/>.</param>
    /// <returns>A execução criada, <see cref="Agents.Domain.AgentsErrors.WorkspaceRequired"/> ou <see cref="Agents.Domain.AgentsErrors.InvalidTransition"/>.</returns>
    public static Result<AgentRun> Queue(
        Guid workspaceId,
        AgentKind kind,
        string idempotencyKey,
        Guid correlationId,
        int attempt = 1)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<AgentRun>.Failure(AgentsErrors.WorkspaceRequired);
        }

        if (attempt < 1)
        {
            return Result<AgentRun>.Failure(AgentsErrors.InvalidTransition);
        }

        var run = new AgentRun(
            Guid.NewGuid(),
            workspaceId,
            kind,
            idempotencyKey ?? string.Empty,
            correlationId,
            AgentRunStatus.Queued,
            attempt,
            DateTime.UtcNow);

        return Result<AgentRun>.Success(run);
    }

    /// <summary>
    /// Marca a execução como em andamento. Só parte de <see cref="AgentRunStatus.Queued"/>.
    /// </summary>
    /// <returns>Sucesso ou <see cref="Agents.Domain.AgentsErrors.InvalidTransition"/>.</returns>
    public Result MarkRunning()
    {
        if (Status != AgentRunStatus.Queued)
        {
            return Result.Failure(AgentsErrors.InvalidTransition);
        }

        Status = AgentRunStatus.Running;
        return Result.Success();
    }

    /// <summary>
    /// Conclui a execução com sucesso. Só parte de <see cref="AgentRunStatus.Running"/>.
    /// Uma segunda chamada em <see cref="AgentRunStatus.Succeeded"/> é idempotente.
    /// </summary>
    /// <returns>Sucesso ou <see cref="Agents.Domain.AgentsErrors.InvalidTransition"/>.</returns>
    public Result Complete()
    {
        if (Status == AgentRunStatus.Succeeded)
        {
            return Result.Success();
        }

        if (Status != AgentRunStatus.Running)
        {
            return Result.Failure(AgentsErrors.InvalidTransition);
        }

        Status = AgentRunStatus.Succeeded;
        return Result.Success();
    }

    /// <summary>
    /// Conclui a execução com falha e grava o código e a descrição do erro.
    /// Só parte de <see cref="AgentRunStatus.Running"/>. Uma segunda chamada em
    /// <see cref="AgentRunStatus.Failed"/> é idempotente e conserva o erro já gravado.
    /// </summary>
    /// <param name="error">Erro da primeira conclusão.</param>
    /// <returns>Sucesso ou <see cref="Agents.Domain.AgentsErrors.InvalidTransition"/>.</returns>
    public Result Fail(Error error)
    {
        if (Status == AgentRunStatus.Failed)
        {
            return Result.Success();
        }

        if (Status != AgentRunStatus.Running)
        {
            return Result.Failure(AgentsErrors.InvalidTransition);
        }

        Status = AgentRunStatus.Failed;
        FailureCode = error.Code;
        FailureDescription = error.Description;
        return Result.Success();
    }
}
