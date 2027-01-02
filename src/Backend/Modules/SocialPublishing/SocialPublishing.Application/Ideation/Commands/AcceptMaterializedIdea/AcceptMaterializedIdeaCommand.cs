using BuildingBlocks.Application.Messaging;
using SocialPublishing.Application.Posts.DTOs;

namespace SocialPublishing.Application.Ideation.Commands.AcceptMaterializedIdea;

/// <summary>
/// Leva o post materializado de um pacote aprovado de Draft a Approved, sem novo token de cliente.
/// Sem atributo de permissão: o host dispara após a materialização, inclusive no fluxo do portal anônimo.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="PostId">Post materializado.</param>
public sealed record AcceptMaterializedIdeaCommand(Guid WorkspaceId, Guid PostId) : ICommand<OrganicPostDto>;
