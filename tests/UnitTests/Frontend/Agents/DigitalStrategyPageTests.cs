using Agents.Application.Dossiers.DTOs;
using Agents.Application.Proposals.DTOs;
using Agents.Application.Runs.DTOs;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Tenants.Application.Auth.DTOs;
using UnitTests.Frontend.Common;
using WebApp.Components.Pages.Agents;
using WebApp.Services.Agents;

namespace UnitTests.Frontend.Agents;

/// <summary>
/// Testes bUnit da página <see cref="DigitalStrategyPage"/> (roadmap 01, subfase 5.4).
/// O cliente HTTP é um substituto. Nenhum teste instancia <c>DbContext</c>.
/// </summary>
public sealed class DigitalStrategyPageTests : BunitTestBase
{
    private readonly IAgentsClient _agentsClient = Substitute.For<IAgentsClient>();

    /// <summary>
    /// Registra o substituto do cliente de agentes e autentica a sessão do layout.
    /// </summary>
    public DigitalStrategyPageTests()
    {
        Services.AddSingleton(_agentsClient);
        TenantSessionStateProvider.SetSession(new AuthenticatedTenantUserDto(
            "token-estrategia",
            "Bearer",
            3600,
            Guid.NewGuid(),
            "ana@agencia.example",
            "Ana",
            "Owner",
            Guid.NewGuid(),
            "agencia",
            null));
    }

    /// <summary>
    /// Sem workspace a página pede a seleção e não consulta a API.
    /// </summary>
    [Fact]
    public void Page_WhenNoWorkspace_ShouldAskToSelectWorkspace()
    {
        var cut = Render<DigitalStrategyPage>();

        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='digital-strategy-select-workspace']").Should().NotBeNull());
        _agentsClient.DidNotReceiveWithAnyArgs().GetClientDossierAsync(default, default);
    }

    /// <summary>
    /// Dossiê vigente aparece com oferta, ICP e versão.
    /// </summary>
    [Fact]
    public void Page_WhenDossierExists_ShouldShowOfferIcpAndVersion()
    {
        var workspaceId = Guid.NewGuid();
        ArrangePage(workspaceId);

        var cut = Render<DigitalStrategyPage>(p => p.Add(x => x.WorkspaceId, workspaceId));

        cut.WaitForAssertion(() =>
        {
            var summary = cut.Find("[data-testid='digital-strategy-dossier']");
            summary.TextContent.Should().Contain("Consultoria de tráfego pago");
            summary.TextContent.Should().Contain("Agências de médio porte no Brasil");
            summary.TextContent.Should().Contain("1");
        });
    }

    /// <summary>
    /// Gerar enfileira Strategist com inputHash strategy-v{versão}.
    /// </summary>
    [Fact]
    public async Task Page_WhenGenerate_ShouldEnqueueStrategistWithStrategyHash()
    {
        var workspaceId = Guid.NewGuid();
        ArrangePage(workspaceId);
        _agentsClient.EnqueueAgentRunAsync(
                workspaceId,
                AgentKind.Strategist,
                "strategy-v1",
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EnqueueAgentRunDto>.Success(
                new EnqueueAgentRunDto(Guid.NewGuid(), AgentRunStatus.Queued, 1))));

        var cut = Render<DigitalStrategyPage>(p => p.Add(x => x.WorkspaceId, workspaceId));
        cut.WaitForAssertion(() => cut.Find("[data-testid='digital-strategy-generate']").Should().NotBeNull());

        await cut.Find("[data-testid='digital-strategy-generate']")
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await _agentsClient.Received(1).EnqueueAgentRunAsync(
            workspaceId,
            AgentKind.Strategist,
            "strategy-v1",
            Arg.Any<Guid?>(),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Atualizar estratégia enfileira Strategist com hash novo que inclui o carimbo UTC.
    /// </summary>
    [Fact]
    public async Task Page_WhenRefresh_ShouldEnqueueStrategistWithNewHash()
    {
        var workspaceId = Guid.NewGuid();
        ArrangePage(workspaceId);
        _agentsClient.EnqueueAgentRunAsync(
                workspaceId,
                AgentKind.Strategist,
                Arg.Is<string>(hash => hash.StartsWith("strategy-v1-", StringComparison.Ordinal) && hash.Length == "strategy-v1-yyyyMMddHHmmss".Length),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EnqueueAgentRunDto>.Success(
                new EnqueueAgentRunDto(Guid.NewGuid(), AgentRunStatus.Queued, 1))));

        var cut = Render<DigitalStrategyPage>(p => p.Add(x => x.WorkspaceId, workspaceId));
        cut.WaitForAssertion(() => cut.Find("[data-testid='digital-strategy-refresh']").Should().NotBeNull());

        await cut.Find("[data-testid='digital-strategy-refresh']")
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await _agentsClient.Received(1).EnqueueAgentRunAsync(
            workspaceId,
            AgentKind.Strategist,
            Arg.Is<string>(hash => hash.StartsWith("strategy-v1-", StringComparison.Ordinal)),
            Arg.Any<Guid?>(),
            Arg.Any<CancellationToken>());
        await _agentsClient.DidNotReceive().EnqueueAgentRunAsync(
            workspaceId,
            AgentKind.Seo,
            Arg.Any<string>(),
            Arg.Any<Guid?>(),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// A página não agenda corrida sozinha ao abrir.
    /// </summary>
    [Fact]
    public void Page_WhenLoaded_ShouldNotEnqueueAutomatically()
    {
        var workspaceId = Guid.NewGuid();
        ArrangePage(workspaceId);

        var cut = Render<DigitalStrategyPage>(p => p.Add(x => x.WorkspaceId, workspaceId));
        cut.WaitForAssertion(() => cut.Find("[data-testid='digital-strategy-generate']").Should().NotBeNull());

        _agentsClient.DidNotReceiveWithAnyArgs().EnqueueAgentRunAsync(default, default, default!, default, default);
    }

    /// <summary>
    /// Proposta pendente mostra mix, lacunas e o plano 30/60/90.
    /// </summary>
    [Fact]
    public void Page_WhenPendingStrategy_ShouldShowMixGapsAndPlan()
    {
        var workspaceId = Guid.NewGuid();
        ArrangePage(workspaceId, pending: [SamplePending(workspaceId)]);

        var cut = Render<DigitalStrategyPage>(p => p.Add(x => x.WorkspaceId, workspaceId));

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='digital-strategy-mix']").TextContent.Should().Contain("MetaAds");
            cut.Find("[data-testid='digital-strategy-mix']").TextContent.Should().Contain("OrganicInstagram");
            cut.Find("[data-testid='digital-strategy-gaps']").TextContent.Should().Contain("brandVoice");
            cut.Find("[data-testid='digital-strategy-plan']").TextContent.Should().Contain("Alinhar oferta e página");
            cut.Find("[data-testid='digital-strategy-plan']").TextContent.Should().Contain("Ligar a conta Meta");
            cut.Find("[data-testid='digital-strategy-plan']").TextContent.Should().Contain("Revisar mix e hipóteses");
        });
    }

    /// <summary>
    /// Aprovar chama o POST da proposta pendente.
    /// </summary>
    [Fact]
    public async Task Page_WhenApprove_ShouldCallApprove()
    {
        var workspaceId = Guid.NewGuid();
        var pending = SamplePending(workspaceId);
        ArrangePage(workspaceId, pending: [pending]);
        _agentsClient.ApproveProposalAsync(pending.ProposalId, workspaceId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<AgentProposalDecisionDto>.Success(
                SampleDecision(pending, ProposalStatus.Approved, null))));

        var cut = Render<DigitalStrategyPage>(p => p.Add(x => x.WorkspaceId, workspaceId));
        cut.WaitForAssertion(() => cut.Find("[data-testid='digital-strategy-approve']").Should().NotBeNull());

        await cut.Find("[data-testid='digital-strategy-approve']")
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await _agentsClient.Received(1).ApproveProposalAsync(
            pending.ProposalId,
            workspaceId,
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Recusar com comentário chama o POST de rejeição.
    /// </summary>
    [Fact]
    public async Task Page_WhenReject_ShouldCallReject()
    {
        var workspaceId = Guid.NewGuid();
        var pending = SamplePending(workspaceId);
        ArrangePage(workspaceId, pending: [pending]);
        _agentsClient.RejectProposalAsync(pending.ProposalId, workspaceId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<AgentProposalDecisionDto>.Success(
                SampleDecision(pending, ProposalStatus.Rejected, "fora do briefing"))));

        var cut = Render<DigitalStrategyPage>(p => p.Add(x => x.WorkspaceId, workspaceId));
        cut.WaitForAssertion(() => cut.Find("[data-testid='digital-strategy-reject-comment']").Should().NotBeNull());
        cut.Find("[data-testid='digital-strategy-reject-comment']").Change("fora do briefing");

        await cut.Find("[data-testid='digital-strategy-reject']")
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await _agentsClient.Received(1).RejectProposalAsync(
            pending.ProposalId,
            workspaceId,
            "fora do briefing",
            Arg.Any<CancellationToken>());
    }

    private void ArrangePage(
        Guid workspaceId,
        IReadOnlyList<PendingAgentProposalDto>? pending = null)
    {
        _agentsClient.GetClientDossierAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<ClientDossierDto>.Success(SampleDossier(workspaceId))));
        _agentsClient.ListAgentRunsAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<AgentRunDto>>.Success([])));
        _agentsClient.ListPendingProposalsAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<PendingAgentProposalDto>>.Success(pending ?? [])));
        _agentsClient.GetCurrentApprovedProposalAsync(workspaceId, AgentKind.Strategist, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<CurrentApprovedProposalDto>.Failure(AgentsErrors.ProposalNotFound)));
    }

    private static ClientDossierDto SampleDossier(Guid workspaceId) =>
        new(
            Guid.NewGuid(),
            workspaceId,
            1,
            DossierStatus.Current,
            "https://cliente.example/oferta",
            "Consultoria de tráfego pago",
            "Agências de médio porte no Brasil",
            5000m,
            [AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds],
            new DossierMarketDto("Brasil", "São Paulo"),
            new DossierRestrictionsDto([], [], []),
            []);

    private static PendingAgentProposalDto SamplePending(Guid workspaceId) =>
        new(
            Guid.NewGuid(),
            workspaceId,
            AgentKind.Strategist,
            Guid.NewGuid(),
            1,
            ProposalStatus.PendingApproval,
            StrategyJson);

    private static AgentProposalDecisionDto SampleDecision(
        PendingAgentProposalDto pending,
        ProposalStatus status,
        string? comment) =>
        new(
            pending.ProposalId,
            pending.WorkspaceId,
            pending.AgentKind,
            pending.RunId,
            pending.Version,
            status,
            Guid.NewGuid(),
            DateTime.UtcNow,
            comment);

    private const string StrategyJson =
        """
        {
          "schema": "agents.strategy.v1",
          "positioning": "Consultoria próxima para agências que precisam de previsibilidade.",
          "offer": "Consultoria de tráfego pago",
          "icp": "Agências de médio porte no Brasil",
          "market": { "country": "Brasil", "city": "São Paulo" },
          "funnel": {
            "attract": { "action": "Publicar prova orgânica semanal" },
            "capture": { "action": "Oferecer diagnóstico na página" },
            "convert": { "action": "Agendar conversa comercial" }
          },
          "channelMix": [
            { "channel": "OrganicInstagram", "role": "Organic", "connected": true, "active": true },
            { "channel": "MetaAds", "role": "Paid", "connected": true, "active": true, "paidSharePercent": 100 }
          ],
          "paidReserve": null,
          "messages": {
            "attract": "Mostre o método com prova e recorte de praça.",
            "capture": "Convide para o diagnóstico.",
            "convert": "Feche a conversa com o próximo passo."
          },
          "kpis": [
            { "name": "Leads", "baseline": null, "target": 40 }
          ],
          "plan": {
            "d30": [ { "action": "Alinhar oferta e página", "owner": "Agency" } ],
            "d60": [ { "action": "Ligar a conta Meta", "owner": "Client" } ],
            "d90": [ { "action": "Revisar mix e hipóteses", "owner": "Agency" } ]
          },
          "hypotheses": [
            { "statement": "Criativo de prova reduz CPA", "channel": "MetaAds", "stopCriterion": "CPA acima de 120 por 7 dias" }
          ],
          "gaps": [ "brandVoice" ],
          "input": {
            "dossierId": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910",
            "dossierVersion": 1,
            "monthlyMediaBudget": 5000,
            "channels": [ "OrganicInstagram", "MetaAds" ],
            "offer": "Consultoria de tráfego pago",
            "icp": "Agências de médio porte no Brasil",
            "market": { "country": "Brasil", "city": "São Paulo" },
            "seoReportId": null,
            "geoReportId": null,
            "paidMetricsPresent": false,
            "socialMetricsPresent": false,
            "connectedChannels": [ "OrganicInstagram", "MetaAds" ]
          },
          "forbiddenTermsSnapshot": [ "garantido" ]
        }
        """;
}
