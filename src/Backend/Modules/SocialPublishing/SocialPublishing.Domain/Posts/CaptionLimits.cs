using SocialPublishing.Domain.Connections;

namespace SocialPublishing.Domain.Posts;

/// <summary>
/// Tetos de tamanho de legenda por rede orgânica e por formato (revisáveis quando a especificação da rede mudar).
/// </summary>
public static class CaptionLimits
{
    /// <summary>
    /// Teto de caracteres para Instagram.
    /// </summary>
    public const int Instagram = 2200;

    /// <summary>
    /// Teto de caracteres para Facebook Page.
    /// </summary>
    public const int FacebookPage = 2200;

    /// <summary>
    /// Teto de caracteres para TikTok.
    /// </summary>
    public const int TikTok = 2200;

    /// <summary>
    /// Teto de caracteres para Story (imagem ou vídeo), menor que o feed.
    /// </summary>
    public const int Story = 250;

    /// <summary>
    /// Obtém o teto de legenda para a plataforma informada, no formato de feed.
    /// </summary>
    /// <param name="platform">Plataforma orgânica.</param>
    /// <returns>Número máximo de caracteres permitidos.</returns>
    public static int GetMaxLength(OrganicPlatform platform) => platform switch
    {
        OrganicPlatform.Instagram => Instagram,
        OrganicPlatform.FacebookPage => FacebookPage,
        OrganicPlatform.TikTok => TikTok,
        _ => Instagram,
    };

    /// <summary>
    /// Obtém o teto de legenda para o par plataforma e formato.
    /// </summary>
    /// <param name="platform">Plataforma orgânica.</param>
    /// <param name="format">Formato de publicação.</param>
    /// <returns>Número máximo de caracteres permitidos.</returns>
    public static int GetMaxLength(OrganicPlatform platform, OrganicPostFormat format) =>
        format is OrganicPostFormat.StoryImage or OrganicPostFormat.StoryVideo
            ? Story
            : GetMaxLength(platform);
}
