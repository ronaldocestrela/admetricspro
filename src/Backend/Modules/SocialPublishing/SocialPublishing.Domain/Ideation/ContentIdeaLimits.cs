namespace SocialPublishing.Domain.Ideation;

/// <summary>
/// Tetos nomeados do pacote de ideias de conteúdo orgânico.
/// </summary>
public static class ContentIdeaLimits
{
    /// <summary>
    /// Quantidade máxima de cenas ou falas no roteiro de Reel, TikTok ou Story em vídeo.
    /// </summary>
    public const int MaxScenes = 12;

    /// <summary>
    /// Quantidade mínima de slides de um carrossel.
    /// </summary>
    public const int MinCarouselSlides = 2;

    /// <summary>
    /// Quantidade máxima de slides de um carrossel.
    /// </summary>
    public const int MaxCarouselSlides = 10;

    /// <summary>
    /// Teto de caracteres do gancho, do ângulo e do CTA.
    /// </summary>
    public const int MaxShortTextLength = 280;

    /// <summary>
    /// Teto de caracteres da direção visual e do texto de cena ou slide.
    /// </summary>
    public const int MaxDirectionLength = 500;
}
