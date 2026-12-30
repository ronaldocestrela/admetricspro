namespace SiteIntelligence.Application.Options;

/// <summary>
/// Opções do provedor de IA da síntese de relatórios de site. Separadas de SocialAi.
/// </summary>
public sealed class SiteAiOptions
{
    /// <summary>
    /// Nome da seção de configuração.
    /// </summary>
    public const string SectionName = "SiteAi";

    /// <summary>
    /// URL base da API compatível com chat completions (sem barra final).
    /// </summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// Identificador do modelo.
    /// </summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>
    /// Chave de API do provedor. Vazia desliga a chamada.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Temperatura de amostragem. O padrão é baixo.
    /// </summary>
    public double Temperature { get; set; } = 0.2;

    /// <summary>
    /// Teto de tokens na resposta.
    /// </summary>
    public int MaxTokens { get; set; } = 800;

    /// <summary>
    /// Timeout HTTP em segundos.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 30;
}
