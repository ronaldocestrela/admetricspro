using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Tenants;
using SocialPublishing.Application.Ideation.DTOs;
using Tenants.Application.Rbac.Attributes;

namespace SocialPublishing.Application.Ideation.Commands.DecideIdeaPackByAgency;

/// <summary>
/// Decisão autenticada da agência quando o contrato do workspace dispensa o portal.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="PackId">Pacote alvo.</param>
/// <param name="Decision">Aprovar, recusar ou pedir ajuste.</param>
/// <param name="Comment">Comentário obrigatório em recusa e ajuste.</param>
[RequireTenantPermission(TenantPermission.SocialApprovalDecide, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record DecideIdeaPackByAgencyCommand(
    Guid WorkspaceId,
    Guid PackId,
    IdeaPackDecision Decision,
    string? Comment) : ICommand<IdeaPackMutationDto>;
