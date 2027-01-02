using BuildingBlocks.Application.Messaging;
using SocialPublishing.Application.Posts.DTOs;

namespace SocialPublishing.Application.Posts.Commands.ExecutePostImageGeneration;

/// <summary>
/// Executa a geração de imagem da corrida <c>ImageGeneration</c>. Sem RBAC de usuário: o consumidor restaura só o tenant.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="PostId">Post aprovado.</param>
public sealed record ExecutePostImageGenerationCommand(Guid WorkspaceId, Guid PostId) : ICommand<OrganicPostDto>;
