using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Tenants;
using SocialPublishing.Application.Ideation.DTOs;
using Tenants.Application.Rbac.Attributes;

namespace SocialPublishing.Application.Ideation.Queries.GetContentIdeaPack;

/// <summary>
/// Lê um pacote de ideias pelo identificador.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="PackId">Identificador do pacote.</param>
[RequireTenantPermission(TenantPermission.SocialRead, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record GetContentIdeaPackQuery(Guid WorkspaceId, Guid PackId) : IQuery<ContentIdeaPackDto>;
