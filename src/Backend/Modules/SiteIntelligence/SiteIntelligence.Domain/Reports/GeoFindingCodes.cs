namespace SiteIntelligence.Domain.Reports;

/// <summary>
/// Códigos estáveis dos achados determinísticos de GEO (citabilidade em motores de resposta).
/// </summary>
public static class GeoFindingCodes
{
    /// <summary>llms.txt ausente, vazio ou não obtido.</summary>
    public const string LlmsTxtMissing = "Geo.LlmsTxtMissing";

    /// <summary>Nome de marca no llms.txt diverge do workspace.</summary>
    public const string BrandInconsistent = "Geo.BrandInconsistent";

    /// <summary>robots.txt bloqueia um crawler de IA na raiz.</summary>
    public const string AiCrawlerBlocked = "Geo.AiCrawlerBlocked";

    /// <summary>Definição da oferta ausente nos primeiros 500 caracteres visíveis.</summary>
    public const string OfferDefinitionMissing = "Geo.OfferDefinitionMissing";

    /// <summary>Página de oferta sem autor ou organização identificável.</summary>
    public const string AuthorMissing = "Geo.AuthorMissing";

    /// <summary>Conteúdo com cara de artigo sem data visível.</summary>
    public const string ArticleDateMissing = "Geo.ArticleDateMissing";

    /// <summary>Percentual sem fonte atribuída no mesmo bloco.</summary>
    public const string UnsourcedStatistic = "Geo.UnsourcedStatistic";

    /// <summary>Grafia da marca diverge entre title, h1 e JSON-LD.</summary>
    public const string BrandSpellingDivergent = "Geo.BrandSpellingDivergent";

    /// <summary>NAP inconsistente entre home e página de contato.</summary>
    public const string NapInconsistent = "Geo.NapInconsistent";

    /// <summary>Página de oferta sem bloco de perguntas frequentes.</summary>
    public const string FaqMissing = "Geo.FaqMissing";
}
