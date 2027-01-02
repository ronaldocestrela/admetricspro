using BuildingBlocks.Application.Messaging;
using SocialPublishing.Application.Posts.DTOs;

namespace SocialPublishing.Application.Posts.Commands.ExecutePostVideoGeneration;

/// <summary>
/// Executa a geração de vídeo da corrida <c>VideoGeneration</c>. Sem RBAC de usuário: o consumidor restaura só o tenant.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="PostId">Post aprovado.</param>
public sealed record ExecutePostVideoGenerationCommand(Guid WorkspaceId, Guid PostId) : ICommand<OrganicPostDto>;
