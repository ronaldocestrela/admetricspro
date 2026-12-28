namespace SiteIntelligence.Application.Seo;

/// <summary>
/// Recorte de um achado enviado ao sintetizador. Sem HTML e sem segredo.
/// </summary>
/// <param name="Code">Código estável do achado.</param>
/// <param name="Severity">Severidade em texto.</param>
/// <param name="Url">URL opcional do achado.</param>
/// <param name="Evidence">Evidência curta.</param>
/// <param name="Recommendation">Recomendação curta.</param>
public sealed record SeoReportFindingSnapshot(
    string Code,
    string Severity,
    string? Url,
    string Evidence,
    string Recommendation);
