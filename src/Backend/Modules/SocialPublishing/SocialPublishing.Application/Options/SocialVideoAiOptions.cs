namespace SocialPublishing.Application.Options;

/// <summary>
/// Opções do provedor Gemini Omni Flash para geração de vídeos orgânicos.
/// </summary>
public sealed class SocialVideoAiOptions
{
    /// <summary>
    /// Nome da seção de configuração.
    /// </summary>
    public const string SectionName = "SocialVideoAi";

    /// <summary>
    /// URL base da API Gemini (sem barra final).
    /// </summary>
    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com";

    /// <summary>
    /// Identificador do modelo de vídeo.
    /// </summary>
    public string Model { get; set; } = "gemini-omni-1.2-flash";

    /// <summary>
    /// Chave de API do provedor.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Resolução de saída (360p, 720p, 1080p ou 4k).
    /// </summary>
    public string Resolution { get; set; } = "1080p";

    /// <summary>
    /// Timeout HTTP em segundos, incluindo poll da entrega por URI.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 240;
}
