namespace Agents.Domain.Runs;

/// <summary>
/// Tipo de agente que pode enfileirar uma execução na plataforma.
/// </summary>
public enum AgentKind
{
    /// <summary>
    /// Analista de SEO.
    /// </summary>
    Seo = 1,

    /// <summary>
    /// Analista de GEO (Generative Engine Optimization).
    /// </summary>
    Geo = 2,

    /// <summary>
    /// Estrategista digital.
    /// </summary>
    Strategist = 3,

    /// <summary>
    /// Ideação de conteúdo para redes sociais.
    /// </summary>
    SocialIdeation = 4,

    /// <summary>
    /// Geração de imagem.
    /// </summary>
    ImageGeneration = 5,

    /// <summary>
    /// Geração de vídeo.
    /// </summary>
    VideoGeneration = 6,

    /// <summary>
    /// Mídia paga na Meta.
    /// </summary>
    PaidMeta = 7,

    /// <summary>
    /// Mídia paga no Google.
    /// </summary>
    PaidGoogle = 8,

    /// <summary>
    /// Mídia paga no TikTok.
    /// </summary>
    PaidTikTok = 9,

    /// <summary>
    /// Mídia paga no Microsoft Advertising.
    /// </summary>
    PaidBing = 10,
}
