using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Tenants;
using SocialPublishing.Application.Ideation.DTOs;
using Tenants.Application.Rbac.Attributes;

namespace SocialPublishing.Application.Ideation.Commands.SubmitIdeaPack;

/// <summary>
/// Envia o pacote ao cliente e reusa ou emite o link de aprovação do workspace.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="PackId">Pacote alvo.</param>
[RequireTenantPermission(TenantPermission.SocialCopilotGenerate, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record SubmitIdeaPackCommand(Guid WorkspaceId, Guid PackId) : ICommand<IdeaPackSubmittedDto>;
