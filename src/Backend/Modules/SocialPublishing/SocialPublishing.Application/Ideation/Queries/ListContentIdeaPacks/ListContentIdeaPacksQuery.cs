using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Tenants;
using SocialPublishing.Application.Ideation.DTOs;
using Tenants.Application.Rbac.Attributes;

namespace SocialPublishing.Application.Ideation.Queries.ListContentIdeaPacks;

/// <summary>
/// Lista pacotes de ideias do workspace cujo intervalo cruza a janela pedida.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="From">Início inclusivo da janela civil.</param>
/// <param name="To">Fim inclusivo da janela civil.</param>
[RequireTenantPermission(TenantPermission.SocialRead, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record ListContentIdeaPacksQuery(
    Guid WorkspaceId,
    DateOnly From,
    DateOnly To) : IQuery<IReadOnlyList<ContentIdeaPackDto>>;
