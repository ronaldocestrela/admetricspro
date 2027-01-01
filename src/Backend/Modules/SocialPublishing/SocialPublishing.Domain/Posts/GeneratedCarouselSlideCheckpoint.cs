using BuildingBlocks.Domain.Abstractions;

namespace SocialPublishing.Domain.Posts;

/// <summary>
/// Checkpoint de um slide de carrossel já gravado no armazenamento, antes da troca da coleção do post.
/// </summary>
public sealed class GeneratedCarouselSlideCheckpoint : Entity<Guid>
{
    private GeneratedCarouselSlideCheckpoint(
        Guid id,
        Guid postId,
        int slideIndex,
        Guid assetId,
        string objectKey,
        string mimeType,
        int width,
        int height,
        DateTime createdAtUtc)
        : base(id)
    {
        PostId = postId;
        SlideIndex = slideIndex;
        AssetId = assetId;
        ObjectKey = objectKey;
        MimeType = mimeType;
        Width = width;
        Height = height;
        CreatedAtUtc = createdAtUtc;
    }

    private GeneratedCarouselSlideCheckpoint()
        : base(Guid.Empty)
    {
        ObjectKey = string.Empty;
        MimeType = string.Empty;
    }

    /// <summary>
    /// Obtém o post dono do carrossel.
    /// </summary>
    public Guid PostId { get; private set; }

    /// <summary>
    /// Obtém o índice do slide, baseado em zero.
    /// </summary>
    public int SlideIndex { get; private set; }

    /// <summary>
    /// Obtém o identificador do ativo.
    /// </summary>
    public Guid AssetId { get; private set; }

    /// <summary>
    /// Obtém a chave durable do objeto.
    /// </summary>
    public string ObjectKey { get; private set; }

    /// <summary>
    /// Obtém o MIME da imagem.
    /// </summary>
    public string MimeType { get; private set; }

    /// <summary>
    /// Obtém a largura em pixels.
    /// </summary>
    public int Width { get; private set; }

    /// <summary>
    /// Obtém a altura em pixels.
    /// </summary>
    public int Height { get; private set; }

    /// <summary>
    /// Obtém o instante UTC de gravação.
    /// </summary>
    public DateTime CreatedAtUtc { get; private set; }

    /// <summary>
    /// Cria um checkpoint de slide já persistido.
    /// </summary>
    /// <param name="postId">Post do carrossel.</param>
    /// <param name="slideIndex">Índice do slide.</param>
    /// <param name="assetId">Ativo gerado.</param>
    /// <param name="objectKey">Chave durable.</param>
    /// <param name="mimeType">MIME da imagem.</param>
    /// <param name="width">Largura.</param>
    /// <param name="height">Altura.</param>
    /// <returns>Checkpoint pronto para persistir.</returns>
    public static GeneratedCarouselSlideCheckpoint Create(
        Guid postId,
        int slideIndex,
        Guid assetId,
        string objectKey,
        string mimeType,
        int width,
        int height) =>
        new(
            Guid.NewGuid(),
            postId,
            slideIndex,
            assetId,
            objectKey,
            mimeType,
            width,
            height,
            DateTime.UtcNow);
}
