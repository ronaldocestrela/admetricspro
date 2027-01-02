namespace SocialPublishing.Domain.Posts;

/// <summary>
/// Tetos de duração do vídeo gerado por IA. Upload manual continua exigindo só duração positiva.
/// </summary>
public static class VideoDurationLimits
{
    /// <summary>
    /// Duração mínima aceita em milissegundos.
    /// </summary>
    public const int MinMilliseconds = 1;

    /// <summary>
    /// Duração alvo padrão em segundos (Reel, TikTok e Story em vídeo).
    /// </summary>
    public const int DefaultSeconds = 15;

    /// <summary>
    /// Teto de duração em segundos para o vídeo gerado nesta fase.
    /// </summary>
    public const int MaxSeconds = 15;

    /// <summary>
    /// Teto de duração em milissegundos.
    /// </summary>
    public const int MaxMilliseconds = MaxSeconds * 1000;

    /// <summary>
    /// Indica se a duração sondada cabe no teto do vídeo gerado.
    /// </summary>
    /// <param name="durationMilliseconds">Duração lida do arquivo.</param>
    /// <returns><c>true</c> quando a duração está entre 1 ms e 15 s.</returns>
    public static bool IsGeneratedDurationValid(int durationMilliseconds) =>
        durationMilliseconds >= MinMilliseconds && durationMilliseconds <= MaxMilliseconds;
}
