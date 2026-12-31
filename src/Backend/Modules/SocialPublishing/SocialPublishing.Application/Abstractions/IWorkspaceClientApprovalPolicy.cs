using BuildingBlocks.Domain.Primitives;

namespace SocialPublishing.Application.Abstractions;

/// <summary>
/// Lê se o workspace exige decisão do cliente no portal de aprovação orgânica.
/// </summary>
public interface IWorkspaceClientApprovalPolicy
{
    /// <summary>
    /// Indica se o portal do cliente é obrigatório.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><c>true</c> quando só o portal pode decidir o pacote.</returns>
    Task<Result<bool>> IsClientApprovalRequiredAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default);
}
