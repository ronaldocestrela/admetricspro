using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Tenants;
using SocialPublishing.Application.Ideation.DTOs;
using Tenants.Application.Rbac.Attributes;

namespace SocialPublishing.Application.Ideation.Commands.MaterializeIdeaPackByAgency;

/// <summary>
/// Retry autenticado da materialização de um pacote aprovado.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="PackId">Pacote aprovado.</param>
[RequireTenantPermission(TenantPermission.SocialCopilotGenerate, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record MaterializeIdeaPackByAgencyCommand(Guid WorkspaceId, Guid PackId)
    : ICommand<MaterializedIdeaPackDto>;
