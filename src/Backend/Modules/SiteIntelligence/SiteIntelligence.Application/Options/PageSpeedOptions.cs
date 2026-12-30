namespace SiteIntelligence.Application.Options;

/// <summary>
/// Opções do PageSpeed Insights. Chave vazia desliga a medição.
/// </summary>
public sealed class PageSpeedOptions
{
    /// <summary>
    /// Nome da seção de configuração.
    /// </summary>
    public const string SectionName = "PageSpeed";

    /// <summary>
    /// Chave da API. Vazia ou em branco desliga a chamada.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// URL base da API PageSpeed Insights v5.
    /// </summary>
    public string BaseUrl { get; set; } = "https://www.googleapis.com/pagespeedonline/v5/runPagespeed";
}
