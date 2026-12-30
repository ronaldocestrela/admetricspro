using Agents.Application.Abstractions;
using Agents.Application.Strategy;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using Integrations.Application.Campaigns.DTOs;
using Integrations.Application.Campaigns.Queries.GetCampaignMetrics;
using NSubstitute;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Domain.Reports;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using Tenants.Application.Integrations.Repositories;
using WebApi.AgentsRuns;

namespace UnitTests.Backend.HostAgents;

/// <summary>
/// Testes do assembler do host: copia DTOs e não deixa o builder ver repositório alheio (subfase 5.1).
/// </summary>
public sealed class StrategyInputAssemblerTests
{
    private readonly IClientDossierRepository _dossiers = Substitute.For<IClientDossierRepository>();
    private readonly IBrandVoiceRepository _brandVoices = Substitute.For<IBrandVoiceRepository>();
    private readonly ISiteReportRepository _reports = Substitute.For<ISiteReportRepository>();
    private readonly IAgentProposalRepository _proposals = Substitute.For<IAgentProposalRepository>();
    private readonly IConnectedAdAccountRepository _adAccounts = Substitute.For<IConnectedAdAccountRepository>();
    private readonly IOrganicConnectionRepository _organic = Substitute.For<IOrganicConnectionRepository>();
    private readonly ICommandBus _bus = Substitute.For<ICommandBus>();
    private readonly TimeProvider _clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero));

    /// <summary>
    /// Sem dossiê o assembler devolve Agents.DossierNotFound e não monta o pacote.
    /// </summary>
    [Fact]
    public async Task AssembleAsync_WhenDossierMissing_ShouldReturnDossierNotFound()
    {
        var workspaceId = Guid.NewGuid();
        _dossiers.GetCurrentByWorkspaceAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns((ClientDossier?)null);

        var result = await CreateAssembler().AssembleAsync(workspaceId, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierNotFound.Code);
        await _brandVoices.DidNotReceive().GetByWorkspaceAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Sem Brand Voice o pacote segue com lacuna. Relatório SEO aprovado entra approved true.
    /// </summary>
    [Fact]
    public async Task AssembleAsync_WhenBrandVoiceMissingAndSeoApproved_ShouldCopyApprovedSlice()
    {
        var workspaceId = Guid.NewGuid();
        SeedDossier(workspaceId);
        _brandVoices.GetByWorkspaceAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns((BrandVoiceProfile?)null);
        var seo = Crawled(workspaceId, SiteReportKind.Seo);
        _reports.ListByWorkspaceAndKindAsync(workspaceId, SiteReportKind.Seo, Arg.Any<CancellationToken>())
            .Returns([seo]);
        _reports.ListByWorkspaceAndKindAsync(workspaceId, SiteReportKind.Geo, Arg.Any<CancellationToken>())
            .Returns([]);
        _reports.GetByIdAsync(seo.Id, Arg.Any<CancellationToken>()).Returns(seo);
        SeedApprovedProposal(workspaceId, AgentKind.Seo, seo.Id);
        _proposals.GetCurrentApprovedByWorkspaceAndKindAsync(workspaceId, AgentKind.Geo, Arg.Any<CancellationToken>())
            .Returns((AgentProposal?)null);
        _adAccounts.GetByWorkspaceIdAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns([]);
        _organic.ListByWorkspaceAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns([]);

        var result = await CreateAssembler().AssembleAsync(workspaceId, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.BrandVoice.Should().BeNull();
        result.Value.Gaps.Should().Contain(StrategyGapCodes.BrandVoice);
        result.Value.Seo.Should().NotBeNull();
        result.Value.Seo!.Approved.Should().BeTrue();
        result.Value.Seo.Findings.Should().NotBeEmpty();
        result.Value.Geo.Should().BeNull();
        result.Value.Gaps.Should().Contain(StrategyGapCodes.GeoReport);
        result.Value.PaidMetrics.Should().BeNull();
        result.Value.Gaps.Should().Contain(StrategyGapCodes.PaidMetrics);
        result.Value.SocialMetrics.Should().BeNull();
        result.Value.Gaps.Should().Contain(StrategyGapCodes.SocialMetrics);
        result.Value.WindowEndUtc.Should().Be(new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc));
        result.Value.WindowStartUtc.Should().Be(result.Value.WindowEndUtc.AddDays(-28));
    }

    /// <summary>
    /// Relatório SEO gerado sem proposta aprovada entra approved false.
    /// </summary>
    [Fact]
    public async Task AssembleAsync_WhenSeoReportExistsWithoutApproval_ShouldMarkUnapproved()
    {
        var workspaceId = Guid.NewGuid();
        SeedDossier(workspaceId);
        SeedBrandVoice(workspaceId);
        var seo = Crawled(workspaceId, SiteReportKind.Seo);
        _reports.ListByWorkspaceAndKindAsync(workspaceId, SiteReportKind.Seo, Arg.Any<CancellationToken>())
            .Returns([seo]);
        _reports.ListByWorkspaceAndKindAsync(workspaceId, SiteReportKind.Geo, Arg.Any<CancellationToken>())
            .Returns([]);
        _proposals.GetCurrentApprovedByWorkspaceAndKindAsync(workspaceId, AgentKind.Seo, Arg.Any<CancellationToken>())
            .Returns((AgentProposal?)null);
        _proposals.GetCurrentApprovedByWorkspaceAndKindAsync(workspaceId, AgentKind.Geo, Arg.Any<CancellationToken>())
            .Returns((AgentProposal?)null);
        _adAccounts.GetByWorkspaceIdAsync(workspaceId, Arg.Any<CancellationToken>()).Returns([]);
        _organic.ListByWorkspaceAsync(workspaceId, Arg.Any<CancellationToken>()).Returns([]);

        var result = await CreateAssembler().AssembleAsync(workspaceId, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Seo!.Approved.Should().BeFalse();
        result.Value.Gaps.Should().Contain(StrategyGapCodes.SeoUnapproved);
        result.Value.BrandVoice.Should().NotBeNull();
    }

    /// <summary>
    /// Conta paga sem métricas devolve campaigns vazio, sem zerar gasto inventado.
    /// </summary>
    [Fact]
    public async Task AssembleAsync_WhenPaidAccountHasNoMetrics_ShouldKeepEmptyCampaigns()
    {
        var workspaceId = Guid.NewGuid();
        SeedDossier(workspaceId);
        SeedBrandVoice(workspaceId);
        _reports.ListByWorkspaceAndKindAsync(workspaceId, Arg.Any<SiteReportKind>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _proposals.GetCurrentApprovedByWorkspaceAndKindAsync(workspaceId, Arg.Any<AgentKind>(), Arg.Any<CancellationToken>())
            .Returns((AgentProposal?)null);
        var account = ConnectedAdAccount.Create(
            Guid.NewGuid(),
            workspaceId,
            "MetaAds",
            "act_1",
            "Conta",
            "BRL").Value;
        _adAccounts.GetByWorkspaceIdAsync(workspaceId, Arg.Any<CancellationToken>()).Returns([account]);
        _organic.ListByWorkspaceAsync(workspaceId, Arg.Any<CancellationToken>()).Returns([]);
        _bus.QueryAsync(Arg.Any<GetCampaignMetricsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result<IReadOnlyList<CampaignMetricDto>>.Success([]));

        var result = await CreateAssembler().AssembleAsync(workspaceId, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PaidMetrics.Should().NotBeNull();
        result.Value.PaidMetrics!.Campaigns.Should().BeEmpty();
        result.Value.PaidMetrics.Spend.Should().BeNull();
        result.Value.Connections!.HasPaidAccount.Should().BeTrue();
    }

    private StrategyInputAssembler CreateAssembler() =>
        new(_dossiers, _brandVoices, _reports, _proposals, _adAccounts, _organic, _bus, _clock);

    private void SeedDossier(Guid workspaceId)
    {
        var dossier = ClientDossier.Create(
            workspaceId,
            "https://cliente.example/oferta",
            "Consultoria de tráfego pago",
            "Agências de médio porte no Brasil",
            5000m,
            [AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds],
            "Brasil",
            "São Paulo",
            ["garantido"],
            [],
            []).Value;
        _dossiers.GetCurrentByWorkspaceAsync(workspaceId, Arg.Any<CancellationToken>()).Returns(dossier);
    }

    private void SeedBrandVoice(Guid workspaceId)
    {
        var profile = BrandVoiceProfile.Create(
            workspaceId,
            "Direto",
            "Gestor",
            [],
            ["milagre"],
            EmojiPolicy.Allowed,
            3,
            25,
            25,
            25,
            25).Value;
        _brandVoices.GetByWorkspaceAsync(workspaceId, Arg.Any<CancellationToken>()).Returns(profile);
    }

    private void SeedApprovedProposal(Guid workspaceId, AgentKind kind, Guid reportId)
    {
        var proposal = AgentProposal.Create(
            workspaceId,
            kind,
            Guid.NewGuid(),
            $"{{\"schema\":\"siteintel.report.v1\",\"reportId\":\"{reportId:D}\",\"kind\":\"{kind}\"}}").Value;
        proposal.Approve(Guid.NewGuid(), DateTime.UtcNow, "ok").IsSuccess.Should().BeTrue();
        _proposals.GetCurrentApprovedByWorkspaceAndKindAsync(workspaceId, kind, Arg.Any<CancellationToken>())
            .Returns(proposal);
    }

    private static SiteReport Crawled(Guid workspaceId, SiteReportKind kind)
    {
        var finding = SiteFinding.Create(
            kind == SiteReportKind.Seo ? "Seo.TitleMissing" : "Geo.LlmsTxtMissing",
            SiteFindingSeverity.High,
            "https://cliente.example/",
            "Achado curto.",
            "Corrigir.").Value;
        return SiteReport.Create(workspaceId, kind, 1, true, [finding]).Value;
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _utcNow;

        public FixedTimeProvider(DateTimeOffset utcNow) => _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}
