namespace SocialPublishing.Domain.Posts;

/// <summary>
/// Slide já gravado no armazenamento, pronto para substituir a coleção do carrossel.
/// </summary>
/// <param name="ObjectKey">Chave durable do objeto.</param>
/// <param name="MimeType">MIME da imagem.</param>
/// <param name="Width">Largura em pixels.</param>
/// <param name="Height">Altura em pixels.</param>
/// <param name="AssetId">Identificador do ativo.</param>
public sealed record GeneratedCarouselSlide(
    string ObjectKey,
    string MimeType,
    int Width,
    int Height,
    Guid AssetId);
