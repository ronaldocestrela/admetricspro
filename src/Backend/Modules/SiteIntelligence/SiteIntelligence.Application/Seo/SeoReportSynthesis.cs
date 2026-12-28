using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Seo;

/// <summary>
/// Síntese já sanitizada: sumário, ações válidas e tokens.
/// </summary>
/// <param name="Summary">Sumário aparado.</param>
/// <param name="Actions">Ações cujo código existe no relatório.</param>
/// <param name="LanguageTokens">Tokens liquidados, já limitados à reserva.</param>
public sealed record SeoReportSynthesis(
    string Summary,
    IReadOnlyList<SiteReportAction> Actions,
    int LanguageTokens);
