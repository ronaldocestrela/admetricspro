using System.Text.Json.Serialization;
using Agents.Domain.Runs;

namespace Agents.Application.Runs.DTOs;

/// <summary>
/// Snapshot consultável de uma execução. Não inclui prompt, payload da proposta nem resposta crua do modelo.
/// </summary>
/// <param name="RunId">Identificador da execução.</param>
/// <param name="WorkspaceId">Workspace dono da execução.</param>
/// <param name="AgentKind">Tipo de agente da execução.</param>
/// <param name="Status">Status atual do ciclo de vida.</param>
/// <param name="Attempt">Número da tentativa gravado na linha.</param>
/// <param name="FailureCode">Código estável da falha, ou nulo fora de <see cref="AgentRunStatus.Failed"/>.</param>
/// <param name="FailureDescription">Descrição da falha, ou nulo fora de <see cref="AgentRunStatus.Failed"/>.</param>
/// <param name="InputHash">Hash opaco de entrada, terceiro segmento da chave idempotente.</param>
/// <param name="IdempotencyKey">Chave idempotente completa da execução.</param>
/// <param name="CorrelationId">Correlação gravada na fila.</param>
/// <param name="QueuedAtUtc">Instante UTC em que a execução entrou na fila.</param>
/// <param name="ProposalId">Proposta originada pela corrida, ou nulo quando ainda não há saída.</param>
public sealed record AgentRunDto(
    Guid RunId,
    Guid WorkspaceId,
    [property: JsonConverter(typeof(JsonStringEnumConverter<AgentKind>))]
    AgentKind AgentKind,
    [property: JsonConverter(typeof(JsonStringEnumConverter<AgentRunStatus>))]
    AgentRunStatus Status,
    int Attempt,
    string? FailureCode,
    string? FailureDescription,
    string InputHash,
    string IdempotencyKey,
    Guid CorrelationId,
    DateTime QueuedAtUtc,
    Guid? ProposalId)
{
    /// <summary>
    /// Projeta o agregado e a proposta de saída, quando existir, para o contrato da API.
    /// </summary>
    /// <param name="run">Execução persistida.</param>
    /// <param name="proposalId">Identificador da proposta ligada à corrida, ou nulo.</param>
    /// <returns>DTO sem prompt e sem JSON da proposta.</returns>
    public static AgentRunDto From(AgentRun run, Guid? proposalId)
    {
        ArgumentNullException.ThrowIfNull(run);

        return new AgentRunDto(
            run.Id,
            run.WorkspaceId,
            run.Kind,
            run.Status,
            run.Attempt,
            run.FailureCode,
            run.FailureDescription,
            ExtractInputHash(run.IdempotencyKey),
            run.IdempotencyKey,
            run.CorrelationId,
            DateTime.SpecifyKind(run.QueuedAtUtc, DateTimeKind.Utc),
            proposalId);
    }

    private static string ExtractInputHash(string idempotencyKey)
    {
        var separator = idempotencyKey.LastIndexOf(':');
        return separator < 0 || separator == idempotencyKey.Length - 1
            ? string.Empty
            : idempotencyKey[(separator + 1)..];
    }
}
