namespace WebApi.Controllers.v1;

/// <summary>
/// Corpo do POST que enfileira uma execução de agente.
/// </summary>
/// <param name="WorkspaceId">Identificador do workspace cliente.</param>
/// <param name="AgentKind">Nome do <c>AgentKind</c>.</param>
/// <param name="InputHash">Hash opaco da entrada.</param>
/// <param name="CorrelationId">Correlação opcional. Vazio gera um identificador novo.</param>
public sealed record EnqueueAgentRunRequest(
    Guid WorkspaceId,
    string? AgentKind,
    string? InputHash,
    Guid? CorrelationId);
