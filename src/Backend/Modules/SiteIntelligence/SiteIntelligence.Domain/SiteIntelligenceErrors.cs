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

    /// <summary>
    /// Erro quando o host da semente não respondeu dentro do teto.
    /// </summary>
    public static Error UrlUnreachable { get; } =
        Error.Failure("Site.UrlUnreachable", "O host do site não respondeu dentro do teto.");

    /// <summary>
    /// Aviso quando o coletor atingiu o teto interno de páginas e seguiu com a amostra.
    /// </summary>
    public static Error CrawlLimitExceeded { get; } =
        Error.Validation("Site.CrawlLimitExceeded", "O coletor atingiu o teto de páginas e interrompeu a amostra.");

    /// <summary>
    /// Achado quando robots.txt proíbe o user-agent do coletor na URL.
    /// </summary>
    public static Error RobotsDisallow { get; } =
        Error.Validation("Site.RobotsDisallow", "O robots.txt proíbe o coletor nesta URL.");

    /// <summary>
    /// Achado quando uma URL coletada devolveu status 4xx ou 5xx.
    /// </summary>
    public static Error HttpError { get; } =
        Error.Failure("Site.HttpError", "A URL coletada devolveu status de erro HTTP.");

    /// <summary>
    /// Erro quando a URL semente não é absoluta https, salvo loopback liberado em teste.
    /// </summary>
    public static Error SeedUrlInvalid { get; } =
        Error.Validation("Site.SeedUrlInvalid", "A URL semente do crawl deve ser absoluta e https.");

    /// <summary>
    /// Falha estável quando o PageSpeed não está configurado ou o provedor não devolve métricas.
    /// </summary>
    public static Error PageSpeedUnavailable { get; } =
        Error.Failure("Site.PageSpeedUnavailable", "A medição de velocidade não está disponível.");

    /// <summary>
    /// Aviso quando a síntese do modelo falha. Os achados determinísticos permanecem.
    /// </summary>
    public static Error SummaryUnavailable { get; } =
        Error.Failure("Site.SummaryUnavailable", "A síntese do relatório não está disponível.");

    /// <summary>
    /// Falha ao renderizar o PDF do relatório a partir do template do módulo.
    /// </summary>
    public static Error PdfRenderFailed { get; } =
        Error.Failure("Site.PdfRenderFailed", "Não foi possível gerar o PDF do relatório.");
}
