using BuildingBlocks.Domain.Primitives;

namespace SiteIntelligence.Domain;

/// <summary>
/// Catálogo estável de erros do bounded context SiteIntelligence.
/// </summary>
public static class SiteIntelligenceErrors
{
    /// <summary>
    /// Erro quando o identificador do workspace é vazio.
    /// </summary>
    public static Error WorkspaceRequired { get; } =
        Error.Validation("Site.WorkspaceRequired", "O identificador do workspace é obrigatório.");

    /// <summary>
    /// Erro quando o achado está fora do contrato: código, severidade, URL, evidência ou recomendação.
    /// </summary>
    public static Error FindingInvalid { get; } =
        Error.Validation("Site.FindingInvalid", "O achado do site está fora do contrato.");

    /// <summary>
    /// Erro quando o relatório está fora do contrato: kind, páginas coletadas ou regra de crawl.
    /// </summary>
    public static Error ReportInvalid { get; } =
        Error.Validation("Site.ReportInvalid", "O relatório do site está fora do contrato.");

    /// <summary>
    /// Erro quando o relatório não existe no workspace do tenant.
    /// </summary>
    public static Error ReportNotFound { get; } =
        Error.NotFound("Site.ReportNotFound", "O relatório do site não foi localizado.");

    /// <summary>
    /// Erro operacional quando a connection string do tenant não foi informada ao migrador.
    /// </summary>
    public static Error ConnectionStringRequired { get; } =
        Error.Validation("Site.ConnectionStringRequired", "A connection string do tenant é obrigatória.");

    /// <summary>
    /// Erro operacional quando a migração do schema siteintel falha ou é cancelada.
    /// </summary>
    public static Error MigrationFailed { get; } =
        Error.Failure("Site.MigrationFailed", "Falha ao aplicar migrações do schema siteintel no banco do tenant.");
}
