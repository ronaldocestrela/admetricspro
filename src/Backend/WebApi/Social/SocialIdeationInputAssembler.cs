using Agents.Application.Abstractions;
using Agents.Domain.Runs;
using Agents.Domain.Strategy;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;

namespace WebApi.Social;

/// <summary>
/// Copia estratégia, Brand Voice, termos do dossiê e redes conectadas para o dossiê de ideação.
/// </summary>
public sealed class SocialIdeationInputAssembler : ISocialIdeationInputAssembler
{
    private readonly IAgentProposalRepository _proposals;
    private readonly IClientDossierRepository _dossiers;
    private readonly IBrandVoiceRepository _brandVoices;
    private readonly IOrganicConnectionRepository _connections;
    private readonly IContentIdeaPackRepository _packs;

    /// <summary>
    /// Inicializa o assembler.
    /// </summary>
    /// <param name="proposals">Propostas vigentes da plataforma.</param>
    /// <param name="dossiers">Dossiê vigente.</param>
    /// <param name="brandVoices">Brand Voice do workspace.</param>
    /// <param name="connections">Conexões orgânicas.</param>
    /// <param name="packs">Pacotes já aprovados, para não repetir gancho.</param>
    public SocialIdeationInputAssembler(
        IAgentProposalRepository proposals,
        IClientDossierRepository dossiers,
        IBrandVoiceRepository brandVoices,
        IOrganicConnectionRepository connections,
        IContentIdeaPackRepository packs)
    {
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _dossiers = dossiers ?? throw new ArgumentNullException(nameof(dossiers));
        _brandVoices = brandVoices ?? throw new ArgumentNullException(nameof(brandVoices));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
    }

    /// <inheritdoc />
    public async Task<Result<Guid>> GetCurrentStrategyProposalIdAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        var current = await _proposals.GetCurrentApprovedByWorkspaceAndKindAsync(
            workspaceId,
            AgentKind.Strategist,
            cancellationToken);
        if (current is null)
        {
            return Result<Guid>.Failure(SocialErrors.StrategyRequired);
        }

        return Result<Guid>.Success(current.Id);
    }

    /// <inheritdoc />
    public async Task<Result<SocialIdeationDossier>> AssembleAsync(
        ContentIdeaPackGeneration generation,
        CancellationToken cancellationToken = default)
    {
        var current = await _proposals.GetCurrentApprovedByWorkspaceAndKindAsync(
            generation.WorkspaceId,
            AgentKind.Strategist,
            cancellationToken);
        if (current is null || current.Id != generation.StrategyProposalId)
        {
            return Result<SocialIdeationDossier>.Failure(SocialErrors.StrategyRequired);
        }

        var document = DigitalStrategyDocument.Create(current.PayloadJson);
        if (document.IsFailure)
        {
            return Result<SocialIdeationDossier>.Failure(SocialErrors.StrategyRequired);
        }

        var brandVoice = await _brandVoices.GetByWorkspaceAsync(generation.WorkspaceId, cancellationToken);
        if (brandVoice is null)
        {
            return Result<SocialIdeationDossier>.Failure(SocialErrors.BrandVoiceNotFound);
        }

        var dossier = await _dossiers.GetCurrentByWorkspaceAsync(generation.WorkspaceId, cancellationToken);
        var forbidden = dossier?.Restrictions.ForbiddenTerms ?? [];

        var connections = await _connections.ListByWorkspaceAsync(generation.WorkspaceId, cancellationToken);
        var platforms = connections
            .Where(connection => connection.Status == OrganicConnectionStatus.Active)
            .Select(connection => connection.Platform)
            .Distinct()
            .ToList();

        var approved = await _packs.ListApprovedByWorkspaceAndRangeAsync(
            generation.WorkspaceId,
            generation.RangeStart,
            generation.RangeEnd,
            cancellationToken);
        var hooks = approved
            .SelectMany(pack => pack.Ideas.Where(idea => !idea.Dropped).Select(idea => idea.Hook))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var strategy = document.Value;
        return Result<SocialIdeationDossier>.Success(
            new SocialIdeationDossier(
                generation.WorkspaceId,
                brandVoice,
                forbidden,
                generation.RangeStart,
                generation.RangeEnd,
                generation.TimeZoneId,
                generation.PostsPerWeek,
                platforms,
                current.Id,
                StrategyCitationKeys.FromPlanCounts(strategy.Plan.D30.Count, strategy.Plan.D60.Count, strategy.Plan.D90.Count),
                strategy.Offer,
                strategy.Icp,
                strategy.Positioning,
                strategy.Plan.D30.Select(item => item.Action).ToList(),
                strategy.Plan.D60.Select(item => item.Action).ToList(),
                strategy.Plan.D90.Select(item => item.Action).ToList(),
                strategy.Messages.Attract,
                strategy.Messages.Capture,
                strategy.Messages.Convert,
                hooks));
    }
}
