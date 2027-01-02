using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Tenants;
using SocialPublishing.Application.Ideation.DTOs;
using Tenants.Application.Rbac.Attributes;

namespace SocialPublishing.Application.Ideation.Queries.GetContentIdeaPackByRun;

/// <summary>
/// Lê o pacote originado por uma corrida.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="RunId">Corrida de origem.</param>
[RequireTenantPermission(TenantPermission.SocialRead, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record GetContentIdeaPackByRunQuery(Guid WorkspaceId, Guid RunId) : IQuery<ContentIdeaPackDto>;
