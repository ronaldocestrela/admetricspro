using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Planning.Videos;

namespace SocialPublishing.Application.Abstractions;

/// <summary>
/// Porta para geração de vídeos orgânicos via modelo Gemini Omni Flash.
/// </summary>
public interface ISocialVideoGenerator
{
    /// <summary>
    /// Gera bytes de vídeo a partir do brief editorial.
    /// </summary>
    /// <param name="brief">Brief determinístico montado no servidor.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Conteúdo binário e MIME, ou falha de transporte/provedor.</returns>
    Task<Result<GeneratedSocialVideo>> GenerateAsync(VideoBrief brief, CancellationToken cancellationToken = default);
}

/// <summary>
/// Vídeo gerado pelo provedor externo.
/// </summary>
/// <param name="Content">Bytes do arquivo MP4.</param>
/// <param name="MimeType">Tipo MIME informado pelo adaptador.</param>
public sealed record GeneratedSocialVideo(byte[] Content, string MimeType);
