using Agents.Application.Abstractions;
using Agents.Domain.Runs;
using Agents.Domain.Strategy;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;

namespace WebApi.Social;

/// <summary>
/// Recarrega Brand Voice, dossiê, redes e citações para a revisão do pacote.
/// </summary>
public sealed class SocialIdeaPackReviewContext : IContentIdeaPackReviewContext
{
    private readonly IAgentProposalRepository _proposals;
    private readonly IClientDossierRepository _dossiers;
    private readonly IBrandVoiceRepository _brandVoices;
    private readonly IOrganicConnectionRepository _connections;

    /// <summary>
    /// Inicializa o contexto de revisão.
    /// </summary>
    /// <param name="proposals">Estratégia vigente.</param>
    /// <param name="dossiers">Dossiê vigente do workspace.</param>
    /// <param name="brandVoices">Brand Voice do workspace.</param>
    /// <param name="connections">Conexões orgânicas ativas.</param>
    public SocialIdeaPackReviewContext(
        IAgentProposalRepository proposals,
        IClientDossierRepository dossiers,
        IBrandVoiceRepository brandVoices,
        IOrganicConnectionRepository connections)
    {
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _dossiers = dossiers ?? throw new ArgumentNullException(nameof(dossiers));
        _brandVoices = brandVoices ?? throw new ArgumentNullException(nameof(brandVoices));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
    }

    /// <inheritdoc />
    public async Task<Result<ContentIdeaPackReviewDossier>> LoadAsync(
        Guid workspaceId,
        Guid strategyProposalId,
        CancellationToken cancellationToken = default)
    {
        var current = await _proposals.GetCurrentApprovedByWorkspaceAndKindAsync(
            workspaceId,
            AgentKind.Strategist,
            cancellationToken);
        if (current is null || current.Id != strategyProposalId)
        {
            return Result<ContentIdeaPackReviewDossier>.Failure(SocialErrors.StrategyRequired);
        }

        var document = DigitalStrategyDocument.Create(current.PayloadJson);
        if (document.IsFailure)
        {
            return Result<ContentIdeaPackReviewDossier>.Failure(SocialErrors.StrategyRequired);
        }

        var brandVoice = await _brandVoices.GetByWorkspaceAsync(workspaceId, cancellationToken);
        if (brandVoice is null)
        {
            return Result<ContentIdeaPackReviewDossier>.Failure(SocialErrors.BrandVoiceNotFound);
        }

        var dossier = await _dossiers.GetCurrentByWorkspaceAsync(workspaceId, cancellationToken);
        var forbidden = dossier?.Restrictions.ForbiddenTerms ?? [];
        var connections = await _connections.ListByWorkspaceAsync(workspaceId, cancellationToken);
        var platforms = connections
            .Where(connection => connection.Status == OrganicConnectionStatus.Active)
            .Select(connection => connection.Platform)
            .ToHashSet();

        var strategy = document.Value;
        return Result<ContentIdeaPackReviewDossier>.Success(
            new ContentIdeaPackReviewDossier(
                brandVoice,
                forbidden,
                platforms,
                StrategyCitationKeys.FromPlanCounts(
                    strategy.Plan.D30.Count,
                    strategy.Plan.D60.Count,
                    strategy.Plan.D90.Count)));
    }
}
