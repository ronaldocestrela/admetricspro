using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;

namespace SocialPublishing.Infrastructure.Media;

/// <summary>
/// Sonda de mídia que reusa o inspetor de cabeçalho JPEG, PNG e MP4.
/// </summary>
public sealed class OrganicMediaProbe : IMediaProbe
{
    private readonly IOrganicMediaMetadataReader _reader;

    /// <summary>
    /// Inicializa a sonda com o leitor de cabeçalho já usado no upload.
    /// </summary>
    /// <param name="reader">Leitor de metadados de mídia orgânica.</param>
    public OrganicMediaProbe(IOrganicMediaMetadataReader reader)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    }

    /// <inheritdoc />
    public async Task<Result<MediaProbeResult>> ProbeAsync(
        Stream content,
        string mimeType,
        CancellationToken cancellationToken = default)
    {
        var read = await _reader.ReadAsync(content, mimeType, cancellationToken);
        if (read.IsFailure)
        {
            return Result<MediaProbeResult>.Failure(read.Error);
        }

        return Result<MediaProbeResult>.Success(
            new MediaProbeResult(read.Value.Width, read.Value.Height, read.Value.DurationMilliseconds));
    }
}
