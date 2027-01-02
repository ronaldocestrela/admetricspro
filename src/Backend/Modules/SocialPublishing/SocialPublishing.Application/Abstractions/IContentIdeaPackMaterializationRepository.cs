using SocialPublishing.Domain.Ideation;

namespace SocialPublishing.Application.Abstractions;

/// <summary>
/// Repositório do snapshot de materialização de um pacote de ideias.
/// </summary>
public interface IContentIdeaPackMaterializationRepository
{
    /// <summary>
    /// Obtém o snapshot do pacote, se existir.
    /// </summary>
    /// <param name="packId">Identificador do pacote.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O snapshot ou <c>null</c>.</returns>
    Task<ContentIdeaPackMaterialization?> GetByPackIdAsync(Guid packId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adiciona um snapshot.
    /// </summary>
    /// <param name="materialization">Agregado a persistir.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task AddAsync(ContentIdeaPackMaterialization materialization, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marca um snapshot existente como modificado.
    /// </summary>
    /// <param name="materialization">Agregado atualizado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task UpdateAsync(ContentIdeaPackMaterialization materialization, CancellationToken cancellationToken = default);
}
