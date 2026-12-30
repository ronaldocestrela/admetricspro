using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Handoffs;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using Agents.Domain.Strategy;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using UnitTests.Backend.Agents;

namespace UnitTests.Backend.Agents.Domain;

/// <summary>
/// Testes unitários da elegibilidade, da abertura e da obsolescência de <see cref="AgentHandoff"/>.
/// </summary>
public sealed class AgentHandoffTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid RunId = Guid.Parse("a1b2c3d4-e5f6-7890-abcd-ef1234567890");
    private static readonly Guid DecidedByUserId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly DateTime DecidedAtUtc = new(2026, 12, 21, 21, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime CreatedAtUtc = new(2026, 12, 21, 21, 5, 0, DateTimeKind.Utc);
    private const string FakePayloadJson = """{"schema":"agents.fake.v1"}""";

    /// <summary>
    /// Estratégia aprovada com Instagram orgânico e Meta Ads em papel Paid libera SocialIdeation e PaidMeta.
    /// </summary>
    [Fact]
    public void OpenFromApprovedStrategy_ComOrganicoEMetaAdsPaid_DeveLiberarSocialEPaidMeta()
    {
        var document = Parse(StrategyPayloadFixtures.OrganicInstagramAndPaidMeta());
        var strategy = SeedApproved(AgentKind.Strategist, document.PayloadJson);
        var dossier = SeedDossier(AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds);

        var destinations = StrategyHandoffEligibility.Resolve(dossier, document);
        destinations.Should().Equal(AgentKind.SocialIdeation, AgentKind.PaidMeta);

        var opened = AgentHandoff.OpenFromApprovedStrategy(strategy, dossier, CreatedAtUtc);

        opened.IsSuccess.Should().BeTrue();
        opened.Value.Select(handoff => handoff.DestinationKind)
            .Should().Equal(AgentKind.SocialIdeation, AgentKind.PaidMeta);
        opened.Value.Should().OnlyContain(handoff =>
            handoff.WorkspaceId == WorkspaceId
            && handoff.SourceProposalId == strategy.Id
            && handoff.SourceKind == AgentKind.Strategist
            && handoff.Status == HandoffStatus.Current
            && handoff.CreatedAtUtc == CreatedAtUtc);
    }

    /// <summary>
    /// Meta Ads no dossiê com papel Organic no mix não abre PaidMeta.
    /// </summary>
    [Fact]
    public void OpenFromApprovedStrategy_MetaAdsComPapelOrganic_DeveLiberarSomenteSocialIdeation()
    {
        var document = Parse(StrategyPayloadFixtures.OrganicInstagramAndOrganicMeta());
        var strategy = SeedApproved(AgentKind.Strategist, document.PayloadJson);
        var dossier = SeedDossier(AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds);

        StrategyHandoffEligibility.Resolve(dossier, document)
            .Should().Equal(AgentKind.SocialIdeation);

        var opened = AgentHandoff.OpenFromApprovedStrategy(strategy, dossier, CreatedAtUtc);

        opened.IsSuccess.Should().BeTrue();
        opened.Value.Should().ContainSingle()
            .Which.DestinationKind.Should().Be(AgentKind.SocialIdeation);
        opened.Value.Should().NotContain(handoff => handoff.DestinationKind == AgentKind.PaidMeta);
    }

    /// <summary>
    /// Meta Ads com papel Both abre PaidMeta.
    /// </summary>
    [Fact]
    public void OpenFromApprovedStrategy_MetaAdsComPapelBoth_DeveLiberarPaidMeta()
    {
        var document = Parse(StrategyPayloadFixtures.OrganicInstagramAndBothMeta());
        var strategy = SeedApproved(AgentKind.Strategist, document.PayloadJson);
        var dossier = SeedDossier(AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds);

        StrategyHandoffEligibility.Resolve(dossier, document)
            .Should().Equal(AgentKind.SocialIdeation, AgentKind.PaidMeta);

        var opened = AgentHandoff.OpenFromApprovedStrategy(strategy, dossier, CreatedAtUtc);

        opened.IsSuccess.Should().BeTrue();
        opened.Value.Select(handoff => handoff.DestinationKind)
            .Should().Equal(AgentKind.SocialIdeation, AgentKind.PaidMeta);
    }

    /// <summary>
    /// Dossiê só com Meta Ads em papel Paid libera SocialIdeation e PaidMeta, sem PaidGoogle.
    /// </summary>
    [Fact]
    public void OpenFromApprovedStrategy_SomenteMetaAds_DeveLiberarSocialEPaidMetaSemPaidGoogle()
    {
        var document = Parse(StrategyPayloadFixtures.PaidOnly(AcquisitionChannel.MetaAds));
        var strategy = SeedApproved(AgentKind.Strategist, document.PayloadJson);
        var dossier = SeedDossier(AcquisitionChannel.MetaAds);

        var destinations = StrategyHandoffEligibility.Resolve(dossier, document);
        destinations.Should().Equal(AgentKind.SocialIdeation, AgentKind.PaidMeta);
        destinations.Should().NotContain(AgentKind.PaidGoogle);

        var opened = AgentHandoff.OpenFromApprovedStrategy(strategy, dossier, CreatedAtUtc);

        opened.IsSuccess.Should().BeTrue();
        opened.Value.Select(handoff => handoff.DestinationKind)
            .Should().Equal(AgentKind.SocialIdeation, AgentKind.PaidMeta);
    }

    /// <summary>
    /// Google Ads no dossiê com papel Paid abre PaidGoogle.
    /// </summary>
    [Fact]
    public void OpenFromApprovedStrategy_GoogleAdsPaid_DeveLiberarPaidGoogle()
    {
        var document = Parse(StrategyPayloadFixtures.PaidOnly(AcquisitionChannel.GoogleAds));
        var strategy = SeedApproved(AgentKind.Strategist, document.PayloadJson);
        var dossier = SeedDossier(AcquisitionChannel.GoogleAds);

        StrategyHandoffEligibility.Resolve(dossier, document)
            .Should().Equal(AgentKind.SocialIdeation, AgentKind.PaidGoogle);

        var opened = AgentHandoff.OpenFromApprovedStrategy(strategy, dossier, CreatedAtUtc);

        opened.IsSuccess.Should().BeTrue();
        opened.Value.Select(handoff => handoff.DestinationKind)
            .Should().Equal(AgentKind.SocialIdeation, AgentKind.PaidGoogle);
    }

    /// <summary>
    /// Canal Ads no dossiê sem item correspondente no mix não abre o kind pago.
    /// </summary>
    [Fact]
    public void Resolve_CanalAdsSemItemNoMix_NaoGeraKindPago()
    {
        var document = Parse(StrategyPayloadFixtures.OrganicOnly());
        var dossier = SeedDossier(AcquisitionChannel.OrganicInstagram, AcquisitionChannel.GoogleAds);

        var destinations = StrategyHandoffEligibility.Resolve(dossier, document);

        destinations.Should().Equal(AgentKind.SocialIdeation);
        destinations.Should().NotContain(AgentKind.PaidGoogle);
    }

    /// <summary>
    /// Lista de canais vazia ainda libera SocialIdeation e nenhum kind pago.
    /// </summary>
    [Fact]
    public void OpenFromApprovedStrategy_CanaisVazios_DeveLiberarSomenteSocialIdeation()
    {
        var document = Parse(StrategyPayloadFixtures.OrganicOnly());
        var strategy = SeedApproved(AgentKind.Strategist, document.PayloadJson);
        var dossier = SeedDossier();

        StrategyHandoffEligibility.Resolve(dossier, document).Should().Equal(AgentKind.SocialIdeation);

        var opened = AgentHandoff.OpenFromApprovedStrategy(strategy, dossier, CreatedAtUtc);

        opened.IsSuccess.Should().BeTrue();
        opened.Value.Should().ContainSingle()
            .Which.DestinationKind.Should().Be(AgentKind.SocialIdeation);
    }

    /// <summary>
    /// Canal pago ausente no dossiê não gera o kind correspondente, mesmo com papel Paid no mix.
    /// </summary>
    [Theory]
    [InlineData(AcquisitionChannel.GoogleAds, AgentKind.PaidGoogle)]
    [InlineData(AcquisitionChannel.TikTokAds, AgentKind.PaidTikTok)]
    [InlineData(AcquisitionChannel.MicrosoftAds, AgentKind.PaidBing)]
    public void Resolve_CanalPagoAusente_NaoGeraKindCorrespondente(
        AcquisitionChannel listed,
        AgentKind expectedPaid)
    {
        var withChannel = SeedDossier(listed);
        StrategyHandoffEligibility.Resolve(withChannel, Parse(StrategyPayloadFixtures.PaidOnly(listed)))
            .Should().Equal(AgentKind.SocialIdeation, expectedPaid);

        var withoutPaid = SeedDossier(AcquisitionChannel.OrganicFacebook);
        var destinations = StrategyHandoffEligibility.Resolve(
            withoutPaid,
            Parse(StrategyPayloadFixtures.PaidOnly(listed)));
        destinations.Should().Equal(AgentKind.SocialIdeation);
        destinations.Should().NotContain(expectedPaid);
        destinations.Should().NotContain(AgentKind.PaidMeta);
    }

    /// <summary>
    /// Canal orgânico não gera kind pago.
    /// </summary>
    [Fact]
    public void Resolve_SomenteCanaisOrganicos_NaoGeraKindPago()
    {
        var dossier = SeedDossier(
            AcquisitionChannel.OrganicInstagram,
            AcquisitionChannel.OrganicFacebook,
            AcquisitionChannel.OrganicTikTok);
        var document = Parse(StrategyPayloadFixtures.Document(
            StrategyPayloadFixtures.MixItem("OrganicInstagram", "Organic"),
            StrategyPayloadFixtures.MixItem("OrganicFacebook", "Organic"),
            StrategyPayloadFixtures.MixItem("OrganicTikTok", "Organic")));

        var destinations = StrategyHandoffEligibility.Resolve(dossier, document);

        destinations.Should().Equal(AgentKind.SocialIdeation);
        destinations.Should().NotContain(
        [
            AgentKind.PaidMeta,
            AgentKind.PaidGoogle,
            AgentKind.PaidTikTok,
            AgentKind.PaidBing
        ]);
    }

    /// <summary>
    /// Payload que não é agents.strategy.v1 não abre handoff.
    /// </summary>
    [Fact]
    public void OpenFromApprovedStrategy_PayloadInvalido_DeveFalharComProposalInvalid()
    {
        var strategy = SeedApproved(AgentKind.Strategist, FakePayloadJson);
        var dossier = SeedDossier(AcquisitionChannel.MetaAds);

        var opened = AgentHandoff.OpenFromApprovedStrategy(strategy, dossier, CreatedAtUtc);

        opened.IsFailure.Should().BeTrue();
        opened.Error.Code.Should().Be(AgentsErrors.ProposalInvalid.Code);
    }

    /// <summary>
    /// Proposta ainda pendente não abre handoff.
    /// </summary>
    [Fact]
    public void OpenFromApprovedStrategy_Pendente_DeveFalharComApprovalRequired()
    {
        var pending = AgentProposal.Create(WorkspaceId, AgentKind.Strategist, RunId, FakePayloadJson).Value;
        var dossier = SeedDossier(AcquisitionChannel.MetaAds);

        var opened = AgentHandoff.OpenFromApprovedStrategy(pending, dossier, CreatedAtUtc);

        opened.IsFailure.Should().BeTrue();
        opened.Error.Code.Should().Be(AgentsErrors.ApprovalRequired.Code);
    }

    /// <summary>
    /// Proposta recusada não abre handoff.
    /// </summary>
    [Fact]
    public void OpenFromApprovedStrategy_Recusada_DeveFalharComApprovalRequired()
    {
        var rejected = AgentProposal.Create(WorkspaceId, AgentKind.Strategist, RunId, FakePayloadJson).Value;
        rejected.Reject(DecidedByUserId, DecidedAtUtc, "fora do briefing").IsSuccess.Should().BeTrue();
        var dossier = SeedDossier(AcquisitionChannel.MetaAds);

        var opened = AgentHandoff.OpenFromApprovedStrategy(rejected, dossier, CreatedAtUtc);

        opened.IsFailure.Should().BeTrue();
        opened.Error.Code.Should().Be(AgentsErrors.ApprovalRequired.Code);
    }

    /// <summary>
    /// Kind diferente de Strategist não abre handoff nesta fase.
    /// </summary>
    [Theory]
    [InlineData(AgentKind.Seo)]
    [InlineData(AgentKind.SocialIdeation)]
    [InlineData(AgentKind.PaidMeta)]
    public void OpenFromApprovedStrategy_KindDiferenteDeStrategist_DeveFalharComApprovalRequired(AgentKind kind)
    {
        var approved = SeedApproved(kind, FakePayloadJson);
        var dossier = SeedDossier(AcquisitionChannel.MetaAds);

        var opened = AgentHandoff.OpenFromApprovedStrategy(approved, dossier, CreatedAtUtc);

        opened.IsFailure.Should().BeTrue();
        opened.Error.Code.Should().Be(AgentsErrors.ApprovalRequired.Code);
    }

    /// <summary>
    /// Workspace vazio na origem devolve Agents.WorkspaceRequired.
    /// </summary>
    [Fact]
    public void Open_ComWorkspaceVazio_DeveFalharComWorkspaceRequired()
    {
        var result = AgentHandoff.Open(
            Guid.Empty,
            Guid.NewGuid(),
            AgentKind.Strategist,
            AgentKind.SocialIdeation,
            CreatedAtUtc);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
    }

    /// <summary>
    /// MarkStale em Current passa a Stale. A segunda chamada é idempotente.
    /// </summary>
    [Fact]
    public void MarkStale_EmCurrent_DeveAposentarESerIdempotente()
    {
        var handoff = AgentHandoff.Open(
            WorkspaceId,
            Guid.NewGuid(),
            AgentKind.Strategist,
            AgentKind.SocialIdeation,
            CreatedAtUtc).Value;

        handoff.Status.Should().Be(HandoffStatus.Current);

        var first = handoff.MarkStale();
        first.IsSuccess.Should().BeTrue();
        handoff.Status.Should().Be(HandoffStatus.Stale);

        var second = handoff.MarkStale();
        second.IsSuccess.Should().BeTrue();
        handoff.Status.Should().Be(HandoffStatus.Stale);
    }

    /// <summary>
    /// Dossiê de outro workspace não abre handoff da estratégia.
    /// </summary>
    [Fact]
    public void OpenFromApprovedStrategy_DossieDeOutroWorkspace_DeveFalhar()
    {
        var strategy = SeedApproved(AgentKind.Strategist, StrategyPayloadFixtures.PaidOnly(AcquisitionChannel.MetaAds));
        var other = ClientDossier.Create(
            Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"),
            "https://cliente.example/oferta",
            "Consultoria",
            "Agências",
            1000m,
            [AcquisitionChannel.MetaAds],
            "Brasil",
            null,
            [],
            [],
            []).Value;

        var opened = AgentHandoff.OpenFromApprovedStrategy(strategy, other, CreatedAtUtc);

        opened.IsFailure.Should().BeTrue();
        opened.Error.Code.Should().Be(AgentsErrors.DossierNotFound.Code);
    }

    private static DigitalStrategyDocument Parse(string payload)
    {
        var created = DigitalStrategyDocument.Create(payload);
        created.IsSuccess.Should().BeTrue();
        return created.Value;
    }

    private static AgentProposal SeedApproved(AgentKind kind, string payloadJson)
    {
        var proposal = AgentProposal.Create(WorkspaceId, kind, RunId, payloadJson).Value;
        proposal.Approve(DecidedByUserId, DecidedAtUtc, "pode seguir").IsSuccess.Should().BeTrue();
        return proposal;
    }

    private static ClientDossier SeedDossier(params AcquisitionChannel[] channels) =>
        ClientDossier.Create(
            WorkspaceId,
            "https://cliente.example/oferta",
            "Consultoria de tráfego pago",
            "Agências de médio porte no Brasil",
            5000m,
            channels,
            "Brasil",
            "São Paulo",
            [],
            [],
            []).Value;
}
