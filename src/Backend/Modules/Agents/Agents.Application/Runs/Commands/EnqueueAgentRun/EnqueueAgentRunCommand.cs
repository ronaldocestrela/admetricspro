using Agents.Application.Runs.DTOs;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;

namespace Agents.Application.Runs.Commands.EnqueueAgentRun;

/// <summary>
/// Enfileira uma execução de agente ou devolve a corrida já existente para a mesma chave.
/// </summary>
/// <param name="WorkspaceId">Identificador do workspace cliente.</param>
/// <param name="Kind">Tipo de agente.</param>
/// <param name="InputHash">Hash opaco da entrada. Sem o separador <c>:</c> e com no máximo 128 caracteres.</param>
/// <param name="CorrelationId">Correlação desta tentativa. Replays de sucesso devolvem a correlação já gravada.</param>
[RequireTenantPermission(TenantPermission.AgentsRunsWrite, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record EnqueueAgentRunCommand(
    Guid WorkspaceId,
    AgentKind Kind,
    string? InputHash,
    Guid CorrelationId) : ICommand<EnqueueAgentRunDto>;
