using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Domain.Connections;

namespace SocialPublishing.Domain.Posts;

/// <summary>
/// Matriz de compatibilidade entre rede orgânica e formato de publicação.
/// </summary>
public static class OrganicFormatSupport
{
    /// <summary>
    /// Valida se o formato é permitido na plataforma informada.
    /// </summary>
    /// <param name="platform">Rede de destino.</param>
    /// <param name="format">Formato de publicação.</param>
    /// <returns>Sucesso ou <see cref="SocialErrors.FormatNotAllowedOnPlatform"/>.</returns>
    public static Result Validate(OrganicPlatform platform, OrganicPostFormat format)
    {
        var allowed = format switch
        {
            OrganicPostFormat.FeedImage => true,
            OrganicPostFormat.FeedCarousel => platform is OrganicPlatform.Instagram or OrganicPlatform.FacebookPage,
            OrganicPostFormat.Reel => platform == OrganicPlatform.Instagram,
            OrganicPostFormat.TikTokVideo => platform == OrganicPlatform.TikTok,
            OrganicPostFormat.StoryImage or OrganicPostFormat.StoryVideo =>
                platform is OrganicPlatform.Instagram or OrganicPlatform.FacebookPage,
            _ => false,
        };

        return allowed
            ? Result.Success()
            : Result.Failure(SocialErrors.FormatNotAllowedOnPlatform);
    }
}
