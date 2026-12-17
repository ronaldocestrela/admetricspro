using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain;

/// <summary>
/// Catálogo estável de erros do bounded context Agents.
/// </summary>
public static class AgentsErrors
{
    /// <summary>
    /// Erro quando o identificador do workspace é vazio.
    /// </summary>
    public static Error WorkspaceRequired { get; } =
        Error.Validation("Agents.WorkspaceRequired", "O identificador do workspace é obrigatório.");

    /// <summary>
    /// Erro quando o dossiê está fora do contrato ou a revisão já foi substituída.
    /// </summary>
    public static Error DossierInvalid { get; } =
        Error.Validation("Agents.DossierInvalid", "O dossiê está fora do contrato.");

    /// <summary>
    /// Erro quando não há revisão vigente do dossiê.
    /// </summary>
    public static Error DossierNotFound { get; } =
        Error.NotFound("Agents.DossierNotFound", "Não há dossiê vigente para este workspace.");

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

    /// <summary>
    /// Erro operacional quando a connection string do tenant não foi informada ao migrador.
    /// </summary>
    public static Error ConnectionStringRequired { get; } =
        Error.Validation("Agents.ConnectionStringRequired", "A connection string do tenant é obrigatória.");

    /// <summary>
    /// Erro operacional quando a migração do schema agents falha ou é cancelada.
    /// </summary>
    public static Error MigrationFailed { get; } =
        Error.Failure("Agents.MigrationFailed", "Falha ao aplicar migrações do schema agents no banco do tenant.");
}
