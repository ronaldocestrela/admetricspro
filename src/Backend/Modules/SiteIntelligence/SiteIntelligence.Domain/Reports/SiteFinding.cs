using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;

namespace SiteIntelligence.Domain.Reports;

/// <summary>
/// Achado tipado de um relatório de site: código estável, severidade, evidência e recomendação.
/// </summary>
public sealed class SiteFinding : Entity<Guid>
{
    private SiteFinding(
        Guid id,
        string code,
        SiteFindingSeverity severity,
        string? url,
        string evidence,
        string recommendation)
        : base(id)
    {
        Code = code;
        Severity = severity;
        Url = url;
        Evidence = evidence;
        Recommendation = recommendation;
    }

    private SiteFinding()
        : base(Guid.Empty)
    {
        Code = string.Empty;
        Evidence = string.Empty;
        Recommendation = string.Empty;
    }

    /// <summary>
    /// Obtém o código estável do achado, já aparado.
    /// </summary>
    public string Code { get; private set; }

    /// <summary>
    /// Obtém a severidade do achado.
    /// </summary>
    public SiteFindingSeverity Severity { get; private set; }

    /// <summary>
    /// Obtém a URL opcional em que o achado foi observado, ou nulo quando o achado é do site.
    /// </summary>
    public string? Url { get; private set; }

    /// <summary>
    /// Obtém a evidência curta do que foi visto, já aparada.
    /// </summary>
    public string Evidence { get; private set; }

    /// <summary>
    /// Obtém a recomendação curta de correção, já aparada.
    /// </summary>
    public string Recommendation { get; private set; }

    /// <summary>
    /// Cria um achado válido ou devolve <see cref="SiteIntelligenceErrors.FindingInvalid"/>.
    /// </summary>
    /// <param name="code">Código estável do achado.</param>
    /// <param name="severity">Severidade conhecida do catálogo.</param>
    /// <param name="url">URL opcional. Nulo ou em branco permanece nulo.</param>
    /// <param name="evidence">Evidência curta obrigatória.</param>
    /// <param name="recommendation">Recomendação curta obrigatória.</param>
    /// <returns>O achado criado ou falha de validação.</returns>
    public static Result<SiteFinding> Create(
        string code,
        SiteFindingSeverity severity,
        string? url,
        string evidence,
        string recommendation)
    {
        var normalizedCode = code?.Trim() ?? string.Empty;
        if (normalizedCode.Length == 0 || normalizedCode.Length > SiteIntelligenceLimits.MaxFindingCodeLength)
        {
            return Result<SiteFinding>.Failure(SiteIntelligenceErrors.FindingInvalid);
        }

        if (!Enum.IsDefined(severity))
        {
            return Result<SiteFinding>.Failure(SiteIntelligenceErrors.FindingInvalid);
        }

        string? normalizedUrl = null;
        if (!string.IsNullOrWhiteSpace(url))
        {
            normalizedUrl = url.Trim();
            if (normalizedUrl.Length > SiteIntelligenceLimits.MaxUrlLength)
            {
                return Result<SiteFinding>.Failure(SiteIntelligenceErrors.FindingInvalid);
            }
        }

        var normalizedEvidence = evidence?.Trim() ?? string.Empty;
        if (normalizedEvidence.Length == 0 || normalizedEvidence.Length > SiteIntelligenceLimits.MaxEvidenceLength)
        {
            return Result<SiteFinding>.Failure(SiteIntelligenceErrors.FindingInvalid);
        }

        var normalizedRecommendation = recommendation?.Trim() ?? string.Empty;
        if (normalizedRecommendation.Length == 0
            || normalizedRecommendation.Length > SiteIntelligenceLimits.MaxRecommendationLength)
        {
            return Result<SiteFinding>.Failure(SiteIntelligenceErrors.FindingInvalid);
        }

        return Result<SiteFinding>.Success(new SiteFinding(
            Guid.NewGuid(),
            normalizedCode,
            severity,
            normalizedUrl,
            normalizedEvidence,
            normalizedRecommendation));
    }
}
