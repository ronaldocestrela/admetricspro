using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Tenants;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Domain.Ideation;
using Tenants.Application.Rbac.Attributes;

namespace SocialPublishing.Application.Ideation.Commands.ReviseContentIdea;

/// <summary>
/// Revisa gancho, roteiro e direção visual de uma ideia enquanto o pacote estiver editável.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="PackId">Pacote alvo.</param>
/// <param name="IdeaId">Ideia alvo.</param>
/// <param name="Hook">Novo gancho.</param>
/// <param name="Angle">Novo ângulo.</param>
/// <param name="Cta">Novo CTA.</param>
/// <param name="VisualDirection">Nova direção visual.</param>
/// <param name="Scenes">Novo roteiro.</param>
/// <param name="Slides">Novos slides.</param>
[RequireTenantPermission(TenantPermission.SocialCopilotGenerate, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record ReviseContentIdeaCommand(
    Guid WorkspaceId,
    Guid PackId,
    Guid IdeaId,
    string Hook,
    string Angle,
    string Cta,
    string? VisualDirection,
    IReadOnlyList<ContentIdeaScene>? Scenes,
    IReadOnlyList<ContentIdeaSlide>? Slides) : ICommand<IdeaPackMutationDto>;
