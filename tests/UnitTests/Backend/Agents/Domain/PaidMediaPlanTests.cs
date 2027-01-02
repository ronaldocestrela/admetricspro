using Agents.Application.Paid;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Paid;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using UnitTests.Backend.Agents;

namespace UnitTests.Backend.Agents.Domain;

/// <summary>
/// Testes do contrato <see cref="PaidMediaPlan"/> e do gate de domínio (roadmap 03, fase 1.1).
/// </summary>
public sealed class PaidMediaPlanTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private const int DaysInMonth = 31;
    private const decimal MonthlyCap = 5000m;

    /// <summary>
    /// Plano válido cita estratégia, rede, objetivo Leads e a hierarquia campanha, conjunto e anúncio.
    /// </summary>
    [Fact]
    public async Task Create_ComPlanoValido_DeveAceitarHierarquiaLeads()
    {
        var created = PaidMediaPlan.Create(PaidPlanPayloadFixtures.ValidMeta());
        created.IsSuccess.Should().BeTrue();
        created.Value.StrategyProposalId.Should().Be(PaidPlanPayloadFixtures.StrategyProposalId);
        created.Value.Network.Should().Be(AcquisitionChannel.MetaAds);
        created.Value.Objective.Should().Be(PaidCampaignObjective.Leads);
        created.Value.Campaigns.Should().HaveCount(2);
        created.Value.Campaigns[0].AdSets.Should().ContainSingle();
        created.Value.Campaigns[0].AdSets[0].Ads.Should().ContainSingle();

        var gate = await EvaluateAsync(created.Value);
        gate.IsSuccess.Should().BeTrue();
    }

    /// <summary>
    /// Orçamento diário vezes os dias do mês acima do teto mensal do dossiê devolve Paid.BudgetAboveCap.
    /// </summary>
    [Fact]
    public async Task Gate_QuandoOrcamentoDiarioVezesDiasDoMesAcimaDoTeto_DeveRetornarBudgetAboveCap()
    {
        var created = PaidMediaPlan.Create(PaidPlanPayloadFixtures.ValidMeta(dailyBudget: 200m, includeRecommendation: false));
        created.IsSuccess.Should().BeTrue();

        var gate = await EvaluateAsync(created.Value);

        gate.IsFailure.Should().BeTrue();
        gate.Error.Code.Should().Be(PaidErrors.BudgetAboveCap.Code);
    }

    /// <summary>
    /// Moeda diferente da moeda injetada do workspace falha a validação.
    /// </summary>
    [Fact]
    public async Task Gate_QuandoMoedaDiferenteDoWorkspace_DeveFalharValidacao()
    {
        var created = PaidMediaPlan.Create(PaidPlanPayloadFixtures.ValidMeta(currency: "USD"));
        created.IsSuccess.Should().BeTrue();

        var gate = await EvaluateAsync(created.Value);

        gate.IsFailure.Should().BeTrue();
        gate.Error.Code.Should().Be(PaidErrors.PlanInvalid.Code);
    }

    /// <summary>
    /// Nome de campanha vazio falha na fábrica.
    /// </summary>
    [Fact]
    public void Create_QuandoNomeDeCampanhaVazio_DeveFalharValidacao()
    {
        var created = PaidMediaPlan.Create(PaidPlanPayloadFixtures.ValidMeta(campaignName: "   "));

        created.IsFailure.Should().BeTrue();
        created.Error.Code.Should().Be(PaidErrors.PlanInvalid.Code);
    }

    /// <summary>
    /// Público com praça fora do dossiê falha o gate.
    /// </summary>
    [Fact]
    public async Task Gate_QuandoPracaForaDoDossie_DeveFalhar()
    {
        var created = PaidMediaPlan.Create(PaidPlanPayloadFixtures.ValidMeta(city: "Rio de Janeiro"));
        created.IsSuccess.Should().BeTrue();

        var gate = await EvaluateAsync(created.Value);

        gate.IsFailure.Should().BeTrue();
        gate.Error.Code.Should().Be(PaidErrors.PlanInvalid.Code);
    }

    /// <summary>
    /// Raio com cidade diferente da praça do dossiê falha o gate.
    /// </summary>
    [Fact]
    public async Task Gate_QuandoRaioForaDaPraca_DeveFalhar()
    {
        var created = PaidMediaPlan.Create(PaidPlanPayloadFixtures.ValidMeta(city: "Campinas", radiusKm: 10m));
        created.IsSuccess.Should().BeTrue();

        var gate = await EvaluateAsync(created.Value);

        gate.IsFailure.Should().BeTrue();
        gate.Error.Code.Should().Be(PaidErrors.PlanInvalid.Code);
    }

    /// <summary>
    /// Lista de interesses acima do teto nomeado falha a fábrica.
    /// </summary>
    [Fact]
    public void Create_QuandoInteressesAcimaDoTeto_DeveFalhar()
    {
        var interests = Enumerable.Range(1, PaidMediaPlanLimits.MaxInterests + 1)
            .Select(index => $"interesse-{index}")
            .ToArray();
        var created = PaidMediaPlan.Create(PaidPlanPayloadFixtures.ValidMeta(interests: interests));

        created.IsFailure.Should().BeTrue();
        created.Error.Code.Should().Be(PaidErrors.PlanInvalid.Code);
    }

    /// <summary>
    /// URL de destino que não é https falha a fábrica.
    /// </summary>
    [Fact]
    public void Create_QuandoUrlNaoEHttps_DeveFalhar()
    {
        var created = PaidMediaPlan.Create(PaidPlanPayloadFixtures.ValidMeta(destinationUrl: "http://cliente.example/oferta"));

        created.IsFailure.Should().BeTrue();
        created.Error.Code.Should().Be(PaidErrors.PlanInvalid.Code);
    }

    /// <summary>
    /// Host diferente do site do dossiê e fora da allowlist falha o gate.
    /// </summary>
    [Fact]
    public async Task Gate_QuandoHostDeDestinoEstranho_DeveFalhar()
    {
        var created = PaidMediaPlan.Create(PaidPlanPayloadFixtures.ValidMeta(destinationUrl: "https://outro.example/oferta"));
        created.IsSuccess.Should().BeTrue();

        var gate = await EvaluateAsync(created.Value);

        gate.IsFailure.Should().BeTrue();
        gate.Error.Code.Should().Be(PaidErrors.PlanInvalid.Code);
    }

    /// <summary>
    /// Host da allowlist curta do dossiê passa mesmo diferente do site.
    /// </summary>
    [Fact]
    public async Task Gate_QuandoHostEstaNaAllowlist_DeveAceitar()
    {
        var created = PaidMediaPlan.Create(PaidPlanPayloadFixtures.ValidMeta(destinationUrl: "https://lp.cliente.example/captura"));
        created.IsSuccess.Should().BeTrue();

        var gate = await EvaluateAsync(created.Value, allowlist: ["lp.cliente.example"]);

        gate.IsSuccess.Should().BeTrue();
    }

    /// <summary>
    /// Criativo de post orgânico aprovado com mídia passa quando o resolvedor encontra o id.
    /// </summary>
    [Fact]
    public async Task Gate_QuandoCriativoOrganicoExiste_DeveAceitar()
    {
        var created = PaidMediaPlan.Create(PaidPlanPayloadFixtures.ValidMeta(includeRecommendation: false));
        created.IsSuccess.Should().BeTrue();

        var gate = await EvaluateAsync(created.Value, knownOrganic: [PaidPlanPayloadFixtures.OrganicPostId]);

        gate.IsSuccess.Should().BeTrue();
    }

    /// <summary>
    /// Criativo do Creative Hub passa quando o resolvedor encontra o id.
    /// </summary>
    [Fact]
    public async Task Gate_QuandoCriativoDoHubExiste_DeveAceitar()
    {
        var created = PaidMediaPlan.Create(
            PaidPlanPayloadFixtures.ValidMeta(creativeKind: "CreativeHub", includeRecommendation: false));
        created.IsSuccess.Should().BeTrue();

        var gate = await EvaluateAsync(created.Value, knownHub: [PaidPlanPayloadFixtures.CreativeHubAssetId]);

        gate.IsSuccess.Should().BeTrue();
    }

    /// <summary>
    /// Referência de criativo inexistente falha o gate.
    /// </summary>
    [Fact]
    public async Task Gate_QuandoCriativoNaoResolve_DeveFalhar()
    {
        var created = PaidMediaPlan.Create(PaidPlanPayloadFixtures.ValidMeta(includeRecommendation: false));
        created.IsSuccess.Should().BeTrue();

        var gate = await EvaluateAsync(created.Value, knownOrganic: []);

        gate.IsFailure.Should().BeTrue();
        gate.Error.Code.Should().Be(PaidErrors.PlanInvalid.Code);
    }

    /// <summary>
    /// Sem strategyProposalId a fábrica devolve Paid.StrategyRequired.
    /// </summary>
    [Fact]
    public void Create_SemEstrategia_DeveRetornarStrategyRequired()
    {
        var created = PaidMediaPlan.Create(PaidPlanPayloadFixtures.ValidMeta(strategyProposalId: Guid.Empty));

        created.IsFailure.Should().BeTrue();
        created.Error.Code.Should().Be(PaidErrors.StrategyRequired.Code);
    }

    /// <summary>
    /// Item ReadyToLaunch sem conta conectada devolve Paid.AccountNotConnected.
    /// </summary>
    [Fact]
    public async Task Gate_QuandoReadyToLaunchSemConta_DeveRetornarAccountNotConnected()
    {
        var created = PaidMediaPlan.Create(PaidPlanPayloadFixtures.ValidMeta(connected: false, includeRecommendation: false));
        created.IsSuccess.Should().BeTrue();

        var gate = await EvaluateAsync(created.Value, connected: false);

        gate.IsFailure.Should().BeTrue();
        gate.Error.Code.Should().Be(PaidErrors.AccountNotConnected.Code);
    }

    /// <summary>
    /// A verba aprovável soma só os itens ReadyToLaunch.
    /// </summary>
    [Fact]
    public void ExtractLaunchBudget_DeveIgnorarRecommendationOnly()
    {
        var created = PaidMediaPlan.Create(PaidPlanPayloadFixtures.ValidMeta(dailyBudget: 50m));
        created.IsSuccess.Should().BeTrue();

        var budget = created.Value.ExtractLaunchBudget(DaysInMonth);

        budget.Amount.Should().Be(50m * DaysInMonth);
        budget.Currency.Should().Be("BRL");
        budget.ReadyItemIds.Should().Equal(PaidPlanPayloadFixtures.ReadyCampaignId);
        budget.ReadyItemIds.Should().NotContain(PaidPlanPayloadFixtures.RecommendationCampaignId);
    }

    private static async Task<Result> EvaluateAsync(
        PaidMediaPlan plan,
        bool connected = true,
        IReadOnlyList<string>? allowlist = null,
        IReadOnlyList<Guid>? knownOrganic = null,
        IReadOnlyList<Guid>? knownHub = null)
    {
        var dossier = ClientDossier.Create(
            WorkspaceId,
            "https://cliente.example/oferta",
            "Consultoria de tráfego pago",
            "Agências de médio porte no Brasil",
            MonthlyCap,
            [AcquisitionChannel.MetaAds],
            "Brasil",
            "São Paulo",
            [],
            [],
            [],
            allowlist).Value;

        var resolver = new FakePaidCreativeResolver(
            knownOrganic ?? [PaidPlanPayloadFixtures.OrganicPostId],
            knownHub ?? [PaidPlanPayloadFixtures.CreativeHubAssetId]);

        return await PaidMediaPlanGate.EvaluateAsync(
            plan,
            new PaidMediaPlanGateContext(
                WorkspaceId,
                dossier,
                "BRL",
                connected,
                DaysInMonth,
                MonthlyCap,
                WorkspaceMonthlyCap: null),
            resolver,
            CancellationToken.None);
    }

    private sealed class FakePaidCreativeResolver : IPaidCreativeResolver
    {
        private readonly HashSet<Guid> _organic;
        private readonly HashSet<Guid> _hub;

        public FakePaidCreativeResolver(IEnumerable<Guid> organic, IEnumerable<Guid> hub)
        {
            _organic = [.. organic];
            _hub = [.. hub];
        }

        /// <inheritdoc />
        public Task<Result> ResolveAsync(
            Guid workspaceId,
            PaidCreativeReference creative,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var known = creative.Kind == PaidCreativeKind.OrganicPost
                ? _organic.Contains(creative.Id)
                : _hub.Contains(creative.Id);
            return Task.FromResult(known ? Result.Success() : Result.Failure(PaidErrors.PlanInvalid));
        }
    }
}
