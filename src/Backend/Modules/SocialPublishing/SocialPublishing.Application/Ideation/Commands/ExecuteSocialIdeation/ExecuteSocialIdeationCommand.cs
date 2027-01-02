using BuildingBlocks.Application.Messaging;

namespace SocialPublishing.Application.Ideation.Commands.ExecuteSocialIdeation;

/// <summary>
/// Executa a ideação da corrida: chama o modelo, aplica o gate e persiste o pacote Proposed.
/// Sem RBAC de usuário, porque o consumidor da plataforma restaura só o tenant.
/// </summary>
/// <param name="WorkspaceId">Workspace da corrida.</param>
/// <param name="RunId">Corrida <c>SocialIdeation</c>.</param>
/// <param name="GenerationId">Pedido com o intervalo.</param>
/// <param name="Dossier">Entrada montada pelo host.</param>
public sealed record ExecuteSocialIdeationCommand(
    Guid WorkspaceId,
    Guid RunId,
    Guid GenerationId,
    SocialIdeationDossier Dossier) : ICommand<SocialIdeationRunResult>;
