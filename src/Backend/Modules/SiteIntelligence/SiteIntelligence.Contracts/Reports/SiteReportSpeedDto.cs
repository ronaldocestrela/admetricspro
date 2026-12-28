namespace SiteIntelligence.Contracts.Reports;

/// <summary>
/// Seção de velocidade do relatório. Métricas nulas quando <paramref name="Status"/> é NotMeasured.
/// </summary>
/// <param name="Status">Measured ou NotMeasured.</param>
/// <param name="Reason">None, MissingApiKey ou ProviderFailed.</param>
/// <param name="LcpMilliseconds">LCP em milissegundos, quando medido.</param>
/// <param name="InpMilliseconds">INP em milissegundos, quando medido.</param>
/// <param name="Cls">CLS, quando medido.</param>
public sealed record SiteReportSpeedDto(
    string Status,
    string Reason,
    double? LcpMilliseconds,
    double? InpMilliseconds,
    double? Cls);
