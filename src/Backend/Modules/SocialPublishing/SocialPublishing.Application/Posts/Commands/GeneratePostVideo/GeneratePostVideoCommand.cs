using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Tenants;
using SocialPublishing.Application.Posts.DTOs;
using Tenants.Application.Rbac.Attributes;

namespace SocialPublishing.Application.Posts.Commands.GeneratePostVideo;

/// <summary>
/// Gera vídeo orgânico para um post aprovado via Gemini Omni Flash.
/// </summary>
/// <param name="WorkspaceId">Workspace proprietário.</param>
/// <param name="PostId">Identificador do post.</param>
[RequireTenantPermission(TenantPermission.SocialCopilotGenerate, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record GeneratePostVideoCommand(Guid WorkspaceId, Guid PostId) : ICommand<OrganicPostDto>;
