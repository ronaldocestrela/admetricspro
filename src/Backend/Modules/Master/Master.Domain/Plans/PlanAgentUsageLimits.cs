using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;
using Master.Domain.Tenants;

namespace Master.Domain.Plans;

/// <summary>
/// Tetos mensais de uso dos agentes de aquisição vinculados ao plano.
/// </summary>
public sealed class PlanAgentUsageLimits : ValueObject
{
    private PlanAgentUsageLimits(
        int monthlyLanguageTokens,
        int monthlyImages,
        int monthlyVideoSeconds,
        int monthlySiteCrawls)
    {
        MonthlyLanguageTokens = monthlyLanguageTokens;
        MonthlyImages = monthlyImages;
        MonthlyVideoSeconds = monthlyVideoSeconds;
        MonthlySiteCrawls = monthlySiteCrawls;
    }

    /// <summary>
    /// Teto mensal de tokens de linguagem.
    /// </summary>
    public int MonthlyLanguageTokens { get; }

    /// <summary>
    /// Teto mensal de imagens geradas.
    /// </summary>
    public int MonthlyImages { get; }

    /// <summary>
    /// Teto mensal de segundos de vídeo gerados.
    /// </summary>
    public int MonthlyVideoSeconds { get; }

    /// <summary>
    /// Teto mensal de crawls de site.
    /// </summary>
    public int MonthlySiteCrawls { get; }

    /// <summary>
    /// Cria os tetos com validação. Zero é válido e bloqueia a classe correspondente.
    /// </summary>
    /// <param name="monthlyLanguageTokens">Teto de tokens. Não pode ser negativo.</param>
    /// <param name="monthlyImages">Teto de imagens. Não pode ser negativo.</param>
    /// <param name="monthlyVideoSeconds">Teto de segundos de vídeo. Não pode ser negativo.</param>
    /// <param name="monthlySiteCrawls">Teto de crawls. Não pode ser negativo.</param>
    /// <returns>Tetos válidos ou falha de validação.</returns>
    public static Result<PlanAgentUsageLimits> Create(
        int monthlyLanguageTokens,
        int monthlyImages,
        int monthlyVideoSeconds,
        int monthlySiteCrawls)
    {
        if (monthlyLanguageTokens < 0)
        {
            return Result<PlanAgentUsageLimits>.Failure(
                Error.Validation("Plan.InvalidLanguageTokens", "O teto mensal de tokens não pode ser negativo."));
        }

        if (monthlyImages < 0)
        {
            return Result<PlanAgentUsageLimits>.Failure(
                Error.Validation("Plan.InvalidImages", "O teto mensal de imagens não pode ser negativo."));
        }

        if (monthlyVideoSeconds < 0)
        {
            return Result<PlanAgentUsageLimits>.Failure(
                Error.Validation("Plan.InvalidVideoSeconds", "O teto mensal de segundos de vídeo não pode ser negativo."));
        }

        if (monthlySiteCrawls < 0)
        {
            return Result<PlanAgentUsageLimits>.Failure(
                Error.Validation("Plan.InvalidSiteCrawls", "O teto mensal de crawls não pode ser negativo."));
        }

        return Result<PlanAgentUsageLimits>.Success(
            new PlanAgentUsageLimits(monthlyLanguageTokens, monthlyImages, monthlyVideoSeconds, monthlySiteCrawls));
    }

    /// <summary>
    /// Tetos padrão do catálogo quando o plano ainda não foi parametrizado.
    /// </summary>
    /// <param name="tier">Tier comercial do inquilino.</param>
    /// <returns>Tetos padrão do tier.</returns>
    public static PlanAgentUsageLimits DefaultForTier(SubscriptionTier tier) =>
        DefaultForTierName(tier.ToString());

    /// <summary>
    /// Tetos padrão pelo nome do tier.
    /// </summary>
    /// <param name="tier">Nome do tier (<c>Trial</c>, <c>Starter</c>, <c>Pro</c> ou <c>Enterprise</c>).</param>
    /// <returns>Tetos padrão do tier.</returns>
    public static PlanAgentUsageLimits DefaultForTierName(string tier) =>
        tier switch
        {
            "Trial" => Create(50_000, 10, 60, 5).Value,
            "Starter" => Create(200_000, 50, 300, 20).Value,
            "Pro" => Create(1_000_000, 200, 1_800, 100).Value,
            "Enterprise" => Create(int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue).Value,
            _ => Create(50_000, 10, 60, 5).Value,
        };

    /// <inheritdoc />
    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return MonthlyLanguageTokens;
        yield return MonthlyImages;
        yield return MonthlyVideoSeconds;
        yield return MonthlySiteCrawls;
    }
}
