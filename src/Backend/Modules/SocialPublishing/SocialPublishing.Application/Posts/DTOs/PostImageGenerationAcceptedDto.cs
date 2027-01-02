namespace SocialPublishing.Application.Posts.DTOs;

/// <summary>
/// Aceite da corrida <c>ImageGeneration</c> disparada pelo post de carrossel ou Story estático.
/// </summary>
/// <param name="RunId">Identificador da corrida.</param>
/// <param name="Status">Status atual da corrida.</param>
/// <param name="Attempt">Tentativa gravada.</param>
/// <param name="PostId">Post alvo da geração.</param>
public sealed record PostImageGenerationAcceptedDto(
    Guid RunId,
    string Status,
    int Attempt,
    Guid PostId);
