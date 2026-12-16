using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain;

/// <summary>
/// Catálogo estável de erros de negócio do bounded context Agents emitidos pelo modelo de execução e proposta.
/// </summary>
public static class AgentsErrors
{
    /// <summary>
    /// Erro quando o identificador do workspace é vazio.
    /// </summary>
    public static Error WorkspaceRequired { get; } =
        Error.Validation("Agents.WorkspaceRequired", "O identificador do workspace é obrigatório.");

    /// <summary>
    /// Erro quando a proposta já foi decidida ou substituída e não aceita nova decisão ou sucessora.
    /// </summary>
    public static Error ProposalSuperseded { get; } =
        Error.Conflict(
            "Agents.ProposalSuperseded",
            "A proposta já foi decidida ou substituída por uma versão mais nova.");

    /// <summary>
    /// Erro quando a transição de status da execução não é permitida pela máquina de estados.
    /// </summary>
    public static Error InvalidTransition { get; } =
        Error.Conflict("Agents.InvalidTransition", "A transição de status da execução não é permitida.");
}
