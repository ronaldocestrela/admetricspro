using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Application.Runs;
using Agents.Application.Strategy;
using Agents.Domain;
using Agents.Domain.Runs;
using Agents.Domain.Usage;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Reports.Commands.BuildGeoReport;
using SiteIntelligence.Application.Reports.Commands.BuildSeoReport;
using SiteIntelligence.Application.Reports.Commands.DiscardSiteReport;
using SiteIntelligence.Application.Reports.Commands.GenerateSiteReportPdf;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation.Commands.DiscardSocialIdeationPack;
using SocialPublishing.Application.Ideation.Commands.ExecuteSocialIdeation;
using SocialPublishing.Application.Posts.Commands.ExecutePostImageGeneration;
using SocialPublishing.Application.Posts.Commands.ExecutePostVideoGeneration;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Posts;
using Tenants.Application.Workspaces.Queries.GetWorkspaceById;
using WebApi.Social;

namespace WebApi.AgentsRuns;

/// <summary>
/// Executor do host: Seo e Geo montam o relatório; Strategist monta o pacote e chama o modelo; SocialIdeation persiste o pacote de ideias; ImageGeneration e VideoGeneration geram a mídia do post; os demais kinds usam o agente falso.
/// </summary>
public sealed class HostAgentRunExecutor : IAgentRunExecutor
{
    /// <summary>
    /// Schema do JSON de proposta que referencia o relatório.
    /// </summary>
    public const string ReportSchema = "siteintel.report.v1";

    /// <summary>
    /// Schema do JSON fino que referencia o pacote de ideias.
    /// </summary>
    public const string IdeaPackSchema = "social.idea-pack.v1";

    /// <summary>
    /// Schema do JSON fino que referencia o post com imagem gerada.
    /// </summary>
    public const string PostImageSchema = "social.post-image.v1";

    /// <summary>
    /// Schema do JSON fino que referencia o post com vídeo gerado.
    /// </summary>
    public const string PostVideoSchema = "social.post-video.v1";

    private readonly ICommandBus _bus;
    private readonly FakeAgentRunExecutor _fallback;
    private readonly IClientDossierRepository _dossiers;
    private readonly IStrategyInputAssembler? _strategyAssembler;
    private readonly IDigitalStrategistAgent? _strategist;
    private readonly ISocialIdeationInputAssembler? _ideationAssembler;
    private readonly IContentIdeaPackGenerationRepository? _generations;
    private readonly IOrganicPostRepository? _posts;
    private readonly IGeneratedCarouselSlideCheckpointRepository? _checkpoints;
    private readonly StrategyProposalGate _strategyGate = new();

    /// <summary>
    /// Inicializa uma nova instância de <see cref="HostAgentRunExecutor"/>.
    /// </summary>
    /// <param name="bus">Barramento in-process para comandos de SiteIntelligence e consulta de workspace.</param>
    /// <param name="fallback">Agente falso dos kinds ainda sem relatório.</param>
    /// <param name="dossiers">Repositório do dossiê vigente. A leitura não passa pela consulta HTTP com RBAC, porque o consumidor restaura só o tenant.</param>
    /// <param name="strategyAssembler">Monta o pacote do estrategista. Nulo só nos testes de Seo/Geo.</param>
    /// <param name="strategist">Porta do modelo do estrategista. Nulo só nos testes de Seo/Geo.</param>
    /// <param name="ideationAssembler">Monta o dossiê de ideação. Nulo só nos testes que não exercitam SocialIdeation.</param>
    /// <param name="generations">Pedidos de geração. Nulo só nos testes que não exercitam SocialIdeation.</param>
    /// <param name="posts">Posts orgânicos. Nulo só nos testes que não exercitam ImageGeneration.</param>
    /// <param name="checkpoints">Checkpoints de slide. Nulo só nos testes que não exercitam ImageGeneration.</param>
    public HostAgentRunExecutor(
        ICommandBus bus,
        FakeAgentRunExecutor fallback,
        IClientDossierRepository dossiers,
        IStrategyInputAssembler? strategyAssembler = null,
        IDigitalStrategistAgent? strategist = null,
        ISocialIdeationInputAssembler? ideationAssembler = null,
        IContentIdeaPackGenerationRepository? generations = null,
        IOrganicPostRepository? posts = null,
        IGeneratedCarouselSlideCheckpointRepository? checkpoints = null)
    {
        _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
        _dossiers = dossiers ?? throw new ArgumentNullException(nameof(dossiers));
        _strategyAssembler = strategyAssembler;
        _strategist = strategist;
        _ideationAssembler = ideationAssembler;
        _generations = generations;
        _posts = posts;
        _checkpoints = checkpoints;
    }

    /// <inheritdoc />
    public async Task<AgentRunExecutionOutcome> ExecuteAsync(AgentRun run, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        cancellationToken.ThrowIfCancellationRequested();

        if (run.Kind == AgentKind.Seo)
        {
            return await ExecuteSeoAsync(run, cancellationToken);
        }

        if (run.Kind == AgentKind.Geo)
        {
            return await ExecuteGeoAsync(run, cancellationToken);
        }

        if (run.Kind == AgentKind.Strategist)
        {
            return await ExecuteStrategistAsync(run, cancellationToken);
        }

        if (run.Kind == AgentKind.SocialIdeation)
        {
            return await ExecuteSocialIdeationAsync(run, cancellationToken);
        }

        if (run.Kind == AgentKind.ImageGeneration)
        {
            return await ExecuteImageGenerationAsync(run, cancellationToken);
        }

        if (run.Kind == AgentKind.VideoGeneration)
        {
            return await ExecuteVideoGenerationAsync(run, cancellationToken);
        }

        return await _fallback.ExecuteAsync(run, cancellationToken);
    }

    /// <inheritdoc />
    public async Task CompensateAsync(AgentRun run, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        cancellationToken.ThrowIfCancellationRequested();

        if (run.Kind is AgentKind.Seo or AgentKind.Geo)
        {
            await _bus.SendAsync(new DiscardSiteReportCommand(run.Id), cancellationToken);
            return;
        }

        if (run.Kind == AgentKind.SocialIdeation)
        {
            await _bus.SendAsync(new DiscardSocialIdeationPackCommand(run.Id), cancellationToken);
            return;
        }

        await _fallback.CompensateAsync(run, cancellationToken);
    }

    private async Task<AgentRunExecutionOutcome> ExecuteSeoAsync(AgentRun run, CancellationToken cancellationToken)
    {
        var dossier = await _dossiers.GetCurrentByWorkspaceAsync(run.WorkspaceId, cancellationToken);
        if (dossier is null)
        {
            return AgentRunExecutionOutcome.Failure(AgentsErrors.DossierNotFound, providerCalled: false, AgentUsageReport.Zero);
        }

        var workspace = await _bus.QueryAsync(new GetWorkspaceByIdQuery(run.WorkspaceId), cancellationToken);
        var workspaceName = workspace.IsSuccess ? workspace.Value.Name : null;

        var built = await _bus.SendAsync(
            new BuildSeoReportCommand(
                run.WorkspaceId,
                run.Id,
                dossier.SiteUrl,
                workspaceName,
                dossier.Offer,
                dossier.Market.Country,
                dossier.Market.City),
            cancellationToken);
        if (built.IsFailure)
        {
            var crawled = CrawlWasAttempted(built.Error);
            return AgentRunExecutionOutcome.Failure(
                built.Error,
                crawled,
                crawled ? new AgentUsageReport(0, 0, 0, 1) : AgentUsageReport.Zero);
        }

        await _bus.SendAsync(
            new GenerateSiteReportPdfCommand(built.Value.Id, run.WorkspaceId),
            cancellationToken);

        return AgentRunExecutionOutcome.Success(
            SerializeReport(built.Value.Id, SiteReportKind.Seo),
            providerCalled: true,
            new AgentUsageReport(built.Value.SynthesisLanguageTokens, 0, 0, 1));
    }

    private async Task<AgentRunExecutionOutcome> ExecuteGeoAsync(AgentRun run, CancellationToken cancellationToken)
    {
        var dossier = await _dossiers.GetCurrentByWorkspaceAsync(run.WorkspaceId, cancellationToken);
        if (dossier is null)
        {
            return AgentRunExecutionOutcome.Failure(AgentsErrors.DossierNotFound, providerCalled: false, AgentUsageReport.Zero);
        }

        var workspace = await _bus.QueryAsync(new GetWorkspaceByIdQuery(run.WorkspaceId), cancellationToken);
        var workspaceName = workspace.IsSuccess ? workspace.Value.Name : null;

        var built = await _bus.SendAsync(
            new BuildGeoReportCommand(
                run.WorkspaceId,
                run.Id,
                dossier.SiteUrl,
                workspaceName,
                dossier.Offer,
                dossier.Market.Country,
                dossier.Market.City),
            cancellationToken);
        if (built.IsFailure)
        {
            var crawled = CrawlWasAttempted(built.Error);
            return AgentRunExecutionOutcome.Failure(
                built.Error,
                crawled,
                crawled ? new AgentUsageReport(0, 0, 0, 1) : AgentUsageReport.Zero);
        }

        await _bus.SendAsync(
            new GenerateSiteReportPdfCommand(built.Value.Report.Id, run.WorkspaceId),
            cancellationToken);

        return AgentRunExecutionOutcome.Success(
            SerializeReport(built.Value.Report.Id, SiteReportKind.Geo),
            providerCalled: true,
            new AgentUsageReport(
                built.Value.Report.SynthesisLanguageTokens,
                0,
                0,
                built.Value.CrawlPerformed ? 1 : 0));
    }

    private async Task<AgentRunExecutionOutcome> ExecuteStrategistAsync(AgentRun run, CancellationToken cancellationToken)
    {
        if (_strategyAssembler is null || _strategist is null)
        {
            return AgentRunExecutionOutcome.Failure(StrategyErrors.ProviderUnavailable, providerCalled: false, AgentUsageReport.Zero);
        }

        var assembled = await _strategyAssembler.AssembleAsync(run.WorkspaceId, cancellationToken);
        if (assembled.IsFailure)
        {
            return AgentRunExecutionOutcome.Failure(assembled.Error, providerCalled: false, AgentUsageReport.Zero);
        }

        var first = await _strategist.GenerateAsync(assembled.Value, correctionHint: null, cancellationToken);
        if (first.IsFailure)
        {
            var providerCalled = first.Error.Code != StrategyErrors.ProviderUnavailable.Code;
            return AgentRunExecutionOutcome.Failure(
                first.Error,
                providerCalled,
                providerCalled ? new AgentUsageReport(0, 0, 0, 0) : AgentUsageReport.Zero);
        }

        var tokens = first.Value.LanguageTokens;
        var stamped = StrategyDocumentStamper.Stamp(first.Value.PayloadJson, assembled.Value);
        var gate = await _strategyGate.EvaluateAsync(stamped, cancellationToken);
        if (gate.IsSuccess)
        {
            return AgentRunExecutionOutcome.Success(gate.Value.PayloadJson, providerCalled: true, new AgentUsageReport(tokens, 0, 0, 0));
        }

        var correction = await _strategist.GenerateAsync(
            assembled.Value,
            $"{gate.Error.Code}: {gate.Error.Description}",
            cancellationToken);
        if (correction.IsFailure)
        {
            if (correction.Error is ITransientIntegrationFailure)
            {
                return AgentRunExecutionOutcome.Failure(correction.Error, providerCalled: true, new AgentUsageReport(tokens, 0, 0, 0));
            }

            return AgentRunExecutionOutcome.Failure(
                AgentsErrors.ProposalInvalid,
                providerCalled: true,
                new AgentUsageReport(tokens, 0, 0, 0));
        }

        tokens += correction.Value.LanguageTokens;
        var stampedCorrection = StrategyDocumentStamper.Stamp(correction.Value.PayloadJson, assembled.Value);
        var second = await _strategyGate.EvaluateAsync(stampedCorrection, cancellationToken);
        if (second.IsFailure)
        {
            return AgentRunExecutionOutcome.Failure(
                AgentsErrors.ProposalInvalid,
                providerCalled: true,
                new AgentUsageReport(tokens, 0, 0, 0));
        }

        return AgentRunExecutionOutcome.Success(
            second.Value.PayloadJson,
            providerCalled: true,
            new AgentUsageReport(tokens, 0, 0, 0));
    }

    private async Task<AgentRunExecutionOutcome> ExecuteSocialIdeationAsync(
        AgentRun run,
        CancellationToken cancellationToken)
    {
        if (_ideationAssembler is null || _generations is null)
        {
            return AgentRunExecutionOutcome.Failure(SocialErrors.IdeaPackInvalid, providerCalled: false, AgentUsageReport.Zero);
        }

        if (!TryReadGenerationId(run, out var generationId))
        {
            return AgentRunExecutionOutcome.Failure(SocialErrors.IdeaPackInvalid, providerCalled: false, AgentUsageReport.Zero);
        }

        var generation = await _generations.GetByIdAsync(generationId, cancellationToken);
        if (generation is null || generation.WorkspaceId != run.WorkspaceId)
        {
            return AgentRunExecutionOutcome.Failure(SocialErrors.IdeaPackNotFound, providerCalled: false, AgentUsageReport.Zero);
        }

        var assembled = await _ideationAssembler.AssembleAsync(generation, cancellationToken);
        if (assembled.IsFailure)
        {
            return AgentRunExecutionOutcome.Failure(assembled.Error, providerCalled: false, AgentUsageReport.Zero);
        }

        var executed = await _bus.SendAsync(
            new ExecuteSocialIdeationCommand(run.WorkspaceId, run.Id, generation.Id, assembled.Value),
            cancellationToken);
        if (executed.IsFailure)
        {
            var providerCalled = executed.Error.Code != SocialErrors.AiConfigurationMissing.Code
                && executed.Error.Code != SocialErrors.StrategyRequired.Code
                && executed.Error.Code != SocialErrors.BrandVoiceNotFound.Code;
            return AgentRunExecutionOutcome.Failure(
                executed.Error,
                providerCalled,
                providerCalled ? new AgentUsageReport(0, 0, 0, 0) : AgentUsageReport.Zero);
        }

        return AgentRunExecutionOutcome.Success(
            SerializeIdeaPack(executed.Value.PackId),
            providerCalled: true,
            new AgentUsageReport(executed.Value.LanguageTokens, 0, 0, 0));
    }

    private async Task<AgentRunExecutionOutcome> ExecuteImageGenerationAsync(
        AgentRun run,
        CancellationToken cancellationToken)
    {
        if (_posts is null)
        {
            return AgentRunExecutionOutcome.Failure(SocialErrors.PostNotFound, providerCalled: false, AgentUsageReport.Zero);
        }

        if (!TryReadPostId(run, out var postId))
        {
            return AgentRunExecutionOutcome.Failure(SocialErrors.PostNotFound, providerCalled: false, AgentUsageReport.Zero);
        }

        var post = await _posts.GetByIdAsync(postId, cancellationToken);
        if (post is null || post.WorkspaceId != run.WorkspaceId)
        {
            return AgentRunExecutionOutcome.Failure(SocialErrors.PostNotFound, providerCalled: false, AgentUsageReport.Zero);
        }

        var executed = await _bus.SendAsync(
            new ExecutePostImageGenerationCommand(run.WorkspaceId, postId),
            cancellationToken);
        if (executed.IsFailure)
        {
            var providerCalled = ProviderWasCalled(executed.Error);
            var generated = providerCalled
                ? await CountGeneratedImagesAsync(postId, cancellationToken)
                : 0;
            return AgentRunExecutionOutcome.Failure(
                executed.Error,
                providerCalled,
                providerCalled ? new AgentUsageReport(0, generated, 0, 0) : AgentUsageReport.Zero);
        }

        var images = executed.Value.Media?.Count ?? 0;
        return AgentRunExecutionOutcome.Success(
            SerializePostImage(postId),
            providerCalled: true,
            new AgentUsageReport(0, images, 0, 0));
    }

    private async Task<int> CountGeneratedImagesAsync(Guid postId, CancellationToken cancellationToken)
    {
        if (_checkpoints is null)
        {
            return 0;
        }

        var checkpoints = await _checkpoints.ListByPostIdAsync(postId, cancellationToken);
        return checkpoints.Count;
    }

    private async Task<AgentRunExecutionOutcome> ExecuteVideoGenerationAsync(
        AgentRun run,
        CancellationToken cancellationToken)
    {
        if (_posts is null)
        {
            return AgentRunExecutionOutcome.Failure(SocialErrors.PostNotFound, providerCalled: false, AgentUsageReport.Zero);
        }

        if (!TryReadPostId(run, out var postId))
        {
            return AgentRunExecutionOutcome.Failure(SocialErrors.PostNotFound, providerCalled: false, AgentUsageReport.Zero);
        }

        var post = await _posts.GetByIdAsync(postId, cancellationToken);
        if (post is null || post.WorkspaceId != run.WorkspaceId)
        {
            return AgentRunExecutionOutcome.Failure(SocialErrors.PostNotFound, providerCalled: false, AgentUsageReport.Zero);
        }

        var executed = await _bus.SendAsync(
            new ExecutePostVideoGenerationCommand(run.WorkspaceId, postId),
            cancellationToken);
        if (executed.IsFailure)
        {
            var providerCalled = VideoProviderWasCalled(executed.Error);
            return AgentRunExecutionOutcome.Failure(
                executed.Error,
                providerCalled,
                providerCalled ? new AgentUsageReport(0, 0, VideoDurationLimits.DefaultSeconds, 0) : AgentUsageReport.Zero);
        }

        var refreshed = await _posts.GetByIdAsync(postId, cancellationToken) ?? post;
        var seconds = ResolveVideoSeconds(refreshed);
        return AgentRunExecutionOutcome.Success(
            SerializePostVideo(postId),
            providerCalled: true,
            new AgentUsageReport(0, 0, seconds, 0));
    }

    private static int ResolveVideoSeconds(OrganicPost post)
    {
        var durationMs = post.Media.FirstOrDefault()?.DurationMilliseconds;
        if (durationMs is null or <= 0)
        {
            return VideoDurationLimits.DefaultSeconds;
        }

        return (int)Math.Ceiling(durationMs.Value / 1000.0);
    }

    private static bool ProviderWasCalled(Error error) =>
        error.Code is "Social.ImageGenerationFailed"
            or "Social.MediaAspectInvalid"
            or "Storage.WriteFailed"
            or "Storage.ReadFailed"
            or "Storage.DeleteFailed"
            or "Storage.ObjectNotFound"
            or "Storage.KeyInvalid";

    private static bool VideoProviderWasCalled(Error error) =>
        error.Code is "Social.VideoGenerationFailed"
            or "Social.VideoProviderTransient"
            or "Social.MediaAspectInvalid"
            or "Social.VideoDurationInvalid"
            or "Social.MediaUnreadable"
            or "Storage.WriteFailed"
            or "Storage.ReadFailed"
            or "Storage.DeleteFailed"
            or "Storage.ObjectNotFound"
            or "Storage.KeyInvalid";

    private static bool TryReadPostId(AgentRun run, out Guid postId)
    {
        postId = Guid.Empty;
        var parts = run.IdempotencyKey.Split(':');
        if (parts.Length != 3)
        {
            return false;
        }

        var hash = parts[2];
        if (hash.Length < 32)
        {
            return false;
        }

        return Guid.TryParseExact(hash[..32], "N", out postId);
    }

    private static string SerializePostImage(Guid postId) =>
        JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["schema"] = PostImageSchema,
            ["postId"] = postId.ToString("D"),
        });

    private static string SerializePostVideo(Guid postId) =>
        JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["schema"] = PostVideoSchema,
            ["postId"] = postId.ToString("D"),
        });

    private static bool TryReadGenerationId(AgentRun run, out Guid generationId)
    {
        generationId = Guid.Empty;
        var parts = run.IdempotencyKey.Split(':');
        return parts.Length == 3 && Guid.TryParseExact(parts[2], "N", out generationId);
    }

    private static string SerializeIdeaPack(Guid packId) =>
        JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["schema"] = IdeaPackSchema,
            ["packId"] = packId.ToString("D"),
        });

    private static bool CrawlWasAttempted(Error error) =>
        error.Code is "Site.UrlUnreachable" or "Site.ReportInvalid";

    private static string SerializeReport(Guid reportId, SiteReportKind kind) =>
        JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["schema"] = ReportSchema,
            ["reportId"] = reportId.ToString("D"),
            ["kind"] = kind.ToString(),
        });
}
