using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Application.Abstractions;

/// <summary>
/// Repositório dos checkpoints de slides de carrossel gerados.
/// </summary>
public interface IGeneratedCarouselSlideCheckpointRepository
{
    /// <summary>
    /// Lista os checkpoints do post, ordenados pelo índice do slide.
    /// </summary>
    /// <param name="postId">Post do carrossel.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Checkpoints existentes.</returns>
    Task<IReadOnlyList<GeneratedCarouselSlideCheckpoint>> ListByPostIdAsync(
        Guid postId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Insere ou substitui o checkpoint do par post + índice.
    /// </summary>
    /// <param name="checkpoint">Checkpoint a gravar.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task UpsertAsync(GeneratedCarouselSlideCheckpoint checkpoint, CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove os checkpoints do post depois da troca bem-sucedida da coleção.
    /// </summary>
    /// <param name="postId">Post do carrossel.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task DeleteByPostIdAsync(Guid postId, CancellationToken cancellationToken = default);
}
