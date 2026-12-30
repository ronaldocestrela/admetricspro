namespace SiteIntelligence.Application.Seo;

/// <summary>
/// Ação crua devolvida pelo modelo, ainda sem sanitização.
/// </summary>
/// <param name="FindingCode">Código citado pelo modelo.</param>
/// <param name="Effort">Esforço em texto.</param>
/// <param name="Impact">Impacto em texto.</param>
public sealed record SeoReportActionDraft(
    string? FindingCode,
    string? Effort,
    string? Impact);
