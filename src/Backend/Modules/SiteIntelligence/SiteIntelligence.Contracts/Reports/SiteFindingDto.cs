namespace SiteIntelligence.Contracts.Reports;

/// <summary>
/// Achado consultável de um relatório de site. Não inclui HTML bruto.
/// </summary>
/// <param name="Id">Identificador do achado.</param>
/// <param name="Code">Código estável do achado.</param>
/// <param name="Severity">Severidade: Critical, High, Medium, Low ou Info.</param>
/// <param name="Url">URL opcional em que o achado foi observado.</param>
/// <param name="Evidence">Evidência curta do que foi visto.</param>
/// <param name="Recommendation">Recomendação curta de correção.</param>
public sealed record SiteFindingDto(
    Guid Id,
    string Code,
    string Severity,
    string? Url,
    string Evidence,
    string Recommendation);
