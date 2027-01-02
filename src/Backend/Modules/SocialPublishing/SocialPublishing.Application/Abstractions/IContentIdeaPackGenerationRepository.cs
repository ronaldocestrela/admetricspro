using SocialPublishing.Domain.Ideation;

namespace SocialPublishing.Application.Abstractions;

/// <summary>
/// Repositório do pedido de geração do pacote de ideias.
/// </summary>
public interface IContentIdeaPackGenerationRepository
{
    /// <summary>
    /// Obtém o pedido pelo identificador.
    /// </summary>
    /// <param name="id">Identificador do pedido.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O pedido ou <c>null</c>.</returns>
    Task<ContentIdeaPackGeneration?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém o pedido vinculado à corrida.
    /// </summary>
    /// <param name="runId">Identificador da corrida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O pedido ou <c>null</c>.</returns>
    Task<ContentIdeaPackGeneration?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adiciona o pedido ao contexto.
    /// </summary>
    /// <param name="generation">Pedido a persistir.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task AddAsync(ContentIdeaPackGeneration generation, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marca o pedido como modificado.
    /// </summary>
    /// <param name="generation">Pedido atualizado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task UpdateAsync(ContentIdeaPackGeneration generation, CancellationToken cancellationToken = default);
}
