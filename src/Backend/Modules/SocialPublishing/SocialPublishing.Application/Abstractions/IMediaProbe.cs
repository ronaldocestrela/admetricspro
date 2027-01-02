using BuildingBlocks.Domain.Primitives;

namespace SocialPublishing.Application.Abstractions;

/// <summary>
/// Lê dimensões e duração de um arquivo de mídia já persistido, sem biblioteca de vídeo no Domain.
/// </summary>
public interface IMediaProbe
{
    /// <summary>
    /// Extrai metadados do fluxo informado.
    /// </summary>
    /// <param name="content">Conteúdo do arquivo.</param>
    /// <param name="mimeType">Tipo MIME declarado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Metadados ou <c>Social.MediaUnreadable</c>.</returns>
    Task<Result<MediaProbeResult>> ProbeAsync(
        Stream content,
        string mimeType,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Metadados sondados de um arquivo de mídia orgânica.
/// </summary>
/// <param name="Width">Largura em pixels.</param>
/// <param name="Height">Altura em pixels.</param>
/// <param name="DurationMilliseconds">Duração em ms; obrigatória para vídeo.</param>
public sealed record MediaProbeResult(int Width, int Height, int? DurationMilliseconds);
