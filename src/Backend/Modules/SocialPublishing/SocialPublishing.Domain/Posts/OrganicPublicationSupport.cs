namespace SocialPublishing.Domain.Posts;

/// <summary>
/// Regras de formato que podem abrir <c>PublicationJob</c> e seguir para o adaptador da rede.
/// </summary>
public static class OrganicPublicationSupport
{
    /// <summary>
    /// Indica se o formato possui adaptador de publicação automática nesta versão.
    /// </summary>
    /// <param name="format">Formato do post orgânico.</param>
    /// <returns><c>true</c> quando o schedule pode criar job; Story permanece bloqueado.</returns>
    public static bool CanCreatePublicationJob(OrganicPostFormat format) =>
        format is OrganicPostFormat.FeedImage
            or OrganicPostFormat.FeedCarousel
            or OrganicPostFormat.Reel
            or OrganicPostFormat.TikTokVideo;
}
