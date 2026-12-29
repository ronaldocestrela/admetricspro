using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain;

/// <summary>
/// Catálogo estável de erros do estrategista digital. Os códigos <c>Strategy.*</c> descrevem o gate;
/// a corrida, na segunda recusa, grava <see cref="AgentsErrors.ProposalInvalid"/>.
/// </summary>
public static class StrategyErrors
{
    /// <summary>
    /// Erro quando a soma dos percentuais pagos não fecha com o orçamento do dossiê.
    /// </summary>
    public static Error BudgetMismatch { get; } =
        Error.Validation("Strategy.BudgetMismatch", "A soma da mídia paga não fecha com o orçamento combinado.");

    /// <summary>
    /// Erro quando a estratégia cita um canal que o dossiê não listou.
    /// </summary>
    public static Error ChannelNotInDossier { get; } =
        Error.Validation("Strategy.ChannelNotInDossier", "A estratégia recomenda um canal fora do dossiê.");

    /// <summary>
    /// Erro quando o dossiê ou o documento não traz oferta ou ICP.
    /// </summary>
    public static Error MissingOffer { get; } =
        Error.Validation("Strategy.MissingOffer", "O dossiê precisa de oferta e ICP para montar a estratégia.");

    /// <summary>
    /// Erro quando o texto da estratégia contém termo proibido do dossiê ou do Brand Voice.
    /// </summary>
    public static Error ForbiddenClaim { get; } =
        Error.Validation("Strategy.ForbiddenClaim", "A estratégia contém um termo proibido do dossiê ou da voz da marca.");

    /// <summary>
    /// Erro estável quando a chave do provedor está vazia ou a resposta não é utilizável. Não chama a rede se a chave faltar.
    /// </summary>
    public static Error ProviderUnavailable { get; } =
        Error.Failure("Strategy.ProviderUnavailable", "O provedor do estrategista não está disponível.");

    /// <summary>
    /// Falha transitória do provedor (429, timeout ou 5xx). A corrida permanece <c>Running</c> para nova tentativa.
    /// </summary>
    public static Error ProviderTransient { get; } = new StrategyProviderTransientFailure();

    private sealed record StrategyProviderTransientFailure()
        : Error("Strategy.ProviderTransient", "O provedor do estrategista falhou de forma transitória.", ErrorType.Failure),
            ITransientIntegrationFailure
    {
        /// <inheritdoc />
        public DateTimeOffset? NextAttemptAtUtc => null;
    }
}
