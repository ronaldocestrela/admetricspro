using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Domain;

namespace SiteIntelligence.Domain.Reports;

/// <summary>
/// Ação da síntese SEO ligada a um achado já calculado. Não cria achado novo.
/// </summary>
public sealed class SiteReportAction : Entity<Guid>
{
    private SiteReportAction(
        Guid id,
        string findingCode,
        SiteReportActionLevel effort,
        SiteReportActionLevel impact)
        : base(id)
    {
        FindingCode = findingCode;
        Effort = effort;
        Impact = impact;
    }

    private SiteReportAction()
        : base(Guid.Empty)
    {
        FindingCode = string.Empty;
    }

    /// <summary>
    /// Obtém o código do achado já presente no relatório.
    /// </summary>
    public string FindingCode { get; private set; }

    /// <summary>
    /// Obtém o esforço estimado da correção.
    /// </summary>
    public SiteReportActionLevel Effort { get; private set; }

    /// <summary>
    /// Obtém o impacto estimado da correção.
    /// </summary>
    public SiteReportActionLevel Impact { get; private set; }

    /// <summary>
    /// Cria uma ação válida ou devolve <see cref="SiteIntelligenceErrors.ReportInvalid"/>.
    /// </summary>
    /// <param name="findingCode">Código do achado. Obrigatório, até o teto do achado.</param>
    /// <param name="effort">Esforço conhecido.</param>
    /// <param name="impact">Impacto conhecido.</param>
    /// <returns>A ação criada ou falha de contrato.</returns>
    public static Result<SiteReportAction> Create(
        string? findingCode,
        SiteReportActionLevel effort,
        SiteReportActionLevel impact)
    {
        var normalizedCode = findingCode?.Trim() ?? string.Empty;
        if (normalizedCode.Length == 0 || normalizedCode.Length > SiteIntelligenceLimits.MaxFindingCodeLength)
        {
            return Result<SiteReportAction>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        if (!Enum.IsDefined(effort) || !Enum.IsDefined(impact))
        {
            return Result<SiteReportAction>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        return Result<SiteReportAction>.Success(new SiteReportAction(
            Guid.NewGuid(),
            normalizedCode,
            effort,
            impact));
    }
}
