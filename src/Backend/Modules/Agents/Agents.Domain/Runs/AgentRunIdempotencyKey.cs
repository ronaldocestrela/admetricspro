using BuildingBlocks.Domain.Primitives;
using AgentsErrors = Agents.Domain.AgentsErrors;

namespace Agents.Domain.Runs;

/// <summary>
/// Monta a chave idempotente de uma execução: workspace, kind e hash de entrada.
/// </summary>
public static class AgentRunIdempotencyKey
{
    /// <summary>
    /// Teto de caracteres do hash de entrada, para a chave caber em <c>nvarchar(256)</c>.
    /// </summary>
    public const int MaxInputHashLength = 128;

    /// <summary>
    /// Compõe <c>{workspaceId:D}:{AgentKind}:{inputHash}</c>.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="kind">Tipo de agente.</param>
    /// <param name="inputHash">Hash opaco da entrada. Sem o separador <c>:</c>.</param>
    /// <returns>A chave, <see cref="Agents.Domain.AgentsErrors.WorkspaceRequired"/> ou <see cref="Agents.Domain.AgentsErrors.IdempotencyKeyInvalid"/>.</returns>
    public static Result<string> Create(Guid workspaceId, AgentKind kind, string? inputHash)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<string>.Failure(AgentsErrors.WorkspaceRequired);
        }

        var hash = inputHash?.Trim() ?? string.Empty;
        if (hash.Length == 0 || hash.Length > MaxInputHashLength || hash.Contains(':'))
        {
            return Result<string>.Failure(AgentsErrors.IdempotencyKeyInvalid);
        }

        return Result<string>.Success($"{workspaceId:D}:{kind}:{hash}");
    }
}
