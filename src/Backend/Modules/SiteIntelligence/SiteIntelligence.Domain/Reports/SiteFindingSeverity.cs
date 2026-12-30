namespace SiteIntelligence.Domain.Reports;

/// <summary>
/// Severidade de um achado do site.
/// </summary>
public enum SiteFindingSeverity
{
    /// <summary>
    /// Impede indexação ou torna a página inutilizável para o objetivo do dossiê.
    /// </summary>
    Critical = 1,

    /// <summary>
    /// Prejudica de forma relevante a descoberta ou a citabilidade.
    /// </summary>
    High = 2,

    /// <summary>
    /// Desvio que deve entrar no plano de correção, sem bloquear o restante.
    /// </summary>
    Medium = 3,

    /// <summary>
    /// Ajuste menor, com impacto limitado.
    /// </summary>
    Low = 4,

    /// <summary>
    /// Observação para decisão consciente, sem recomendar ação automática.
    /// </summary>
    Info = 5,
}
