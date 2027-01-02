namespace SocialPublishing.Application.Posts.DTOs;

/// <summary>
/// Aceite da corrida <c>VideoGeneration</c> disparada pelo post de Reel, TikTok ou Story em vídeo.
/// </summary>
/// <param name="RunId">Identificador da corrida.</param>
/// <param name="Status">Status atual da corrida.</param>
/// <param name="Attempt">Tentativa gravada.</param>
/// <param name="PostId">Post alvo da geração.</param>
public sealed record PostVideoGenerationAcceptedDto(
    Guid RunId,
    string Status,
    int Attempt,
    Guid PostId);
