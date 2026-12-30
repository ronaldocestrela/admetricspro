using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Tenants;
using SocialPublishing.Application.Ideation.DTOs;
using Tenants.Application.Rbac.Attributes;

namespace SocialPublishing.Application.Ideation.Commands.AcceptIdeaPackGeneration;

/// <summary>
/// Aceita o pedido de geração do pacote de ideias e persiste o intervalo da corrida.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="RangeStart">Início inclusivo.</param>
/// <param name="RangeEnd">Fim inclusivo.</param>
/// <param name="TimeZoneId">Fuso IANA.</param>
/// <param name="PostsPerWeek">Teto semanal (1–7).</param>
/// <param name="StrategyProposalId">Estratégia vigente resolvida pelo host.</param>
[RequireTenantPermission(TenantPermission.SocialCopilotGenerate, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record AcceptIdeaPackGenerationCommand(
    Guid WorkspaceId,
    DateOnly RangeStart,
    DateOnly RangeEnd,
    string TimeZoneId,
    int PostsPerWeek,
    Guid StrategyProposalId) : ICommand<AcceptedIdeaPackGenerationDto>;
