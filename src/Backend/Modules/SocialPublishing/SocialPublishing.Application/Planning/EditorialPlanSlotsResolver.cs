using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Planning.Agent;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Planning;

namespace SocialPublishing.Application.Planning;

/// <summary>
/// Resolve a grade de slots via agente (quando habilitado) ou planner determinístico.
/// </summary>
public sealed class EditorialPlanSlotsResolver
{
    private readonly IEditorialPlanningAgentPolicy _agentPolicy;
    private readonly IEditorialPlanningAgent _planningAgent;
    private readonly EditorialPlanningDossierBuilder _dossierBuilder;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="EditorialPlanSlotsResolver"/>.
    /// </summary>
    public EditorialPlanSlotsResolver(
        IEditorialPlanningAgentPolicy agentPolicy,
        IEditorialPlanningAgent planningAgent,
        EditorialPlanningDossierBuilder dossierBuilder)
    {
        _agentPolicy = agentPolicy ?? throw new ArgumentNullException(nameof(agentPolicy));
        _planningAgent = planningAgent ?? throw new ArgumentNullException(nameof(planningAgent));
        _dossierBuilder = dossierBuilder ?? throw new ArgumentNullException(nameof(dossierBuilder));
    }

    /// <summary>
    /// Obtém slots, origem e justificativa opcional.
    /// </summary>
    /// <param name="tenantId">Tenant atual.</param>
    /// <param name="request">Parâmetros do plano.</param>
    /// <param name="brandVoice">DNA de marca.</param>
    /// <param name="connections">Conexões do workspace.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Resultado com slots e metadados de origem.</returns>
    public async Task<Result<EditorialPlanSlotsResolution>> ResolveAsync(
        Guid tenantId,
        EditorialPlanSlotsRequest request,
        BrandVoiceProfile brandVoice,
        IReadOnlyList<OrganicConnection> connections,
        CancellationToken cancellationToken)
    {
        var deterministic = EditorialCalendarPlanner.Plan(
            brandVoice,
            request.RangeStart,
            request.RangeEnd,
            request.TimeZoneId,
            request.PostsPerWeek,
            request.Seed);

        if (deterministic.IsFailure)
        {
            return Result<EditorialPlanSlotsResolution>.Failure(deterministic.Error);
        }

        if (!await _agentPolicy.IsAgentEnabledAsync(tenantId, cancellationToken))
        {
            return Result<EditorialPlanSlotsResolution>.Success(
                new EditorialPlanSlotsResolution(
                    deterministic.Value,
                    EditorialPlanningSource.Deterministic,
                    Rationale: null));
        }

        var dossier = await _dossierBuilder.BuildAsync(
            request.WorkspaceId,
            brandVoice,
            request.RangeStart,
            request.RangeEnd,
            request.TimeZoneId,
            request.PostsPerWeek,
            request.Seed,
            connections,
            cancellationToken);

        var agentResult = await _planningAgent.ProposeAsync(dossier, cancellationToken);
        if (agentResult.IsFailure)
        {
            return Result<EditorialPlanSlotsResolution>.Success(
                new EditorialPlanSlotsResolution(
                    deterministic.Value,
                    EditorialPlanningSource.Deterministic,
                    Rationale: null));
        }

        var connectedPlatforms = connections
            .Where(c => c.Status == OrganicConnectionStatus.Active)
            .Select(c => c.Platform)
            .ToHashSet();

        var gateResult = EditorialPlanProposalGate.Accept(
            brandVoice,
            request.RangeStart,
            request.RangeEnd,
            request.TimeZoneId,
            request.PostsPerWeek,
            connectedPlatforms,
            agentResult.Value.Proposal);

        if (gateResult.IsFailure)
        {
            return Result<EditorialPlanSlotsResolution>.Success(
                new EditorialPlanSlotsResolution(
                    deterministic.Value,
                    EditorialPlanningSource.Deterministic,
                    Rationale: null));
        }

        return Result<EditorialPlanSlotsResolution>.Success(
            new EditorialPlanSlotsResolution(
                gateResult.Value,
                EditorialPlanningSource.Agent,
                agentResult.Value.Rationale));
    }
}

/// <summary>
/// Parâmetros para resolução de slots editoriais.
/// </summary>
/// <param name="WorkspaceId">Workspace alvo.</param>
/// <param name="RangeStart">Data inicial.</param>
/// <param name="RangeEnd">Data final.</param>
/// <param name="TimeZoneId">Fuso IANA.</param>
/// <param name="PostsPerWeek">Posts por semana.</param>
/// <param name="Seed">Semente.</param>
public sealed record EditorialPlanSlotsRequest(
    Guid WorkspaceId,
    DateOnly RangeStart,
    DateOnly RangeEnd,
    string TimeZoneId,
    int PostsPerWeek,
    int Seed);

/// <summary>
/// Resultado da resolução de slots com origem e justificativa.
/// </summary>
/// <param name="Slots">Slots a materializar.</param>
/// <param name="Source">Origem determinística ou agente.</param>
/// <param name="Rationale">Justificativa do agente.</param>
public sealed record EditorialPlanSlotsResolution(
    IReadOnlyList<EditorialSlot> Slots,
    EditorialPlanningSource Source,
    string? Rationale);