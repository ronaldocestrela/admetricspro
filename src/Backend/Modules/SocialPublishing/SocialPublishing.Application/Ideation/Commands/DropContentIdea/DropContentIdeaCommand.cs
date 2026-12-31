using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Tenants;
using SocialPublishing.Application.Ideation.DTOs;
using Tenants.Application.Rbac.Attributes;

namespace SocialPublishing.Application.Ideation.Commands.DropContentIdea;

/// <summary>
/// Dropa uma ideia na revisão da agência e revalida as quotas do pacote.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="PackId">Pacote alvo.</param>
/// <param name="IdeaId">Ideia a dropar.</param>
[RequireTenantPermission(TenantPermission.SocialCopilotGenerate, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record DropContentIdeaCommand(
    Guid WorkspaceId,
    Guid PackId,
    Guid IdeaId) : ICommand<IdeaPackMutationDto>;
