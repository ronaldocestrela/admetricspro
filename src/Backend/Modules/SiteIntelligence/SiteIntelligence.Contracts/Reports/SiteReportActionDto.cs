namespace SiteIntelligence.Contracts.Reports;

/// <summary>
/// Ação da síntese ligada a um achado já calculado.
/// </summary>
/// <param name="FindingCode">Código do achado presente no relatório.</param>
/// <param name="Effort">Esforço estimado: Low, Medium ou High.</param>
/// <param name="Impact">Impacto estimado: Low, Medium ou High.</param>
public sealed record SiteReportActionDto(
    string FindingCode,
    string Effort,
    string Impact);
