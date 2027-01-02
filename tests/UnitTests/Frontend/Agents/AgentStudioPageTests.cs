using Agents.Application.Dossiers.DTOs;
using Agents.Application.Handoffs.DTOs;
using Agents.Application.Proposals.DTOs;
using Agents.Application.Runs.DTOs;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Handoffs;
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
/// Testes bUnit da página <see cref="AgentStudioPage"/>.
/// O cliente HTTP é um substituto. Nenhum teste instancia <c>DbContext</c>.
/// </summary>
public sealed class AgentStudioPageTests : BunitTestBase
{
    private readonly IAgentsClient _agentsClient = Substitute.For<IAgentsClient>();

    /// <summary>
    /// Registra o substituto do cliente de agentes e autentica a sessão do layout.
    /// </summary>
    public AgentStudioPageTests()
    {
        Services.AddSingleton(_agentsClient);
        TenantSessionStateProvider.SetSession(new AuthenticatedTenantUserDto(
            "token-estudio",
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
        var cut = Render<AgentStudioPage>();

        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='agent-studio-select-workspace']").Should().NotBeNull());
        _agentsClient.DidNotReceiveWithAnyArgs().GetClientDossierAsync(default, default);
    }

    /// <summary>
    /// Dossiê ausente mostra o estado vazio e o atalho para o formulário.
    /// </summary>
    [Fact]
    public void Page_WhenDossierMissing_ShouldShowEmptyStateAndFormLink()
    {
        var workspaceId = Guid.NewGuid();
        ArrangeStudio(workspaceId, dossierMissing: true);

        var cut = Render<AgentStudioPage>(p => p.Add(x => x.WorkspaceId, workspaceId));

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='agent-studio-dossier-missing']").Should().NotBeNull();
            var link = cut.Find("[data-testid='agent-studio-dossier-link']");
            link.GetAttribute("href").Should().Contain($"/workspaces/{workspaceId}/agents/dossier");
        });
    }

    /// <summary>
    /// Lista corridas com kind, status, tentativa e código de falha.
    /// </summary>
    [Fact]
    public void Page_WhenRunsExist_ShouldListKindStatusAttemptAndFailure()
    {
        var workspaceId = Guid.NewGuid();
        var failed = SampleRun(workspaceId, AgentRunStatus.Failed, AgentsErrors.ProposalInvalid.Code);
        ArrangeStudio(workspaceId, runs: [failed]);

        var cut = Render<AgentStudioPage>(p => p.Add(x => x.WorkspaceId, workspaceId));

        cut.WaitForAssertion(() =>
        {
            var row = cut.Find("[data-testid='agent-studio-run']");
            row.TextContent.Should().Contain("Seo");
            row.TextContent.Should().Contain("Failed");
            row.TextContent.Should().Contain("1");
            row.TextContent.Should().Contain(AgentsErrors.ProposalInvalid.Code);
        });
    }

    /// <summary>
    /// Lista vazia não monta o painel de acompanhamento.
    /// </summary>
    [Fact]
    public void Page_WhenNoRuns_ShouldKeepEmptyStateWithoutStatusPanel()
    {
        var workspaceId = Guid.NewGuid();
        ArrangeStudio(workspaceId);

        var cut = Render<AgentStudioPage>(p => p.Add(x => x.WorkspaceId, workspaceId));

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='agent-studio-runs-empty']").Should().NotBeNull();
            cut.FindAll("[data-testid='agent-run-status']").Count.Should().Be(0);
        });
        _agentsClient.DidNotReceiveWithAnyArgs().GetAgentRunAsync(default, default, default);
    }

    /// <summary>
    /// Corrida <c>Queued</c> monta o painel e consulta o <c>GET</c> da execução.
    /// </summary>
    [Fact]
    public void Page_WhenQueuedRun_ShouldMountStatusPanelAndGetRun()
    {
        var workspaceId = Guid.NewGuid();
        var queued = SampleRun(workspaceId, AgentRunStatus.Queued, null);
        ArrangeStudio(workspaceId, runs: [queued]);

        var cut = Render<AgentStudioPage>(p => p.Add(x => x.WorkspaceId, workspaceId));

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='agent-run-status']").Should().NotBeNull();
            _agentsClient.Received().GetAgentRunAsync(queued.RunId, workspaceId, Arg.Any<CancellationToken>());
        });
    }

    /// <summary>
    /// Proposta pendente mostra aprovar e recusar.
    /// </summary>
    [Fact]
    public void Page_WhenPendingProposal_ShouldShowApproveAndRejectButtons()
    {
        var workspaceId = Guid.NewGuid();
        var pending = SamplePending(workspaceId);
        ArrangeStudio(workspaceId, pending: [pending]);

        var cut = Render<AgentStudioPage>(p => p.Add(x => x.WorkspaceId, workspaceId));

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='agent-studio-pending']").TextContent.Should().Contain("Seo");
            cut.Find("[data-testid='agent-studio-approve']").Should().NotBeNull();
            cut.Find("[data-testid='agent-studio-reject']").Should().NotBeNull();
        });
    }

    /// <summary>
    /// Recusa sem comentário não chama a API.
    /// </summary>
    [Fact]
    public async Task Page_WhenRejectWithoutComment_ShouldNotCallApi()
    {
        var workspaceId = Guid.NewGuid();
        var pending = SamplePending(workspaceId);
        ArrangeStudio(workspaceId, pending: [pending]);

        var cut = Render<AgentStudioPage>(p => p.Add(x => x.WorkspaceId, workspaceId));
        cut.WaitForAssertion(() => cut.Find("[data-testid='agent-studio-reject']").Should().NotBeNull());

        await cut.Find("[data-testid='agent-studio-reject']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await _agentsClient.DidNotReceiveWithAnyArgs().RejectProposalAsync(default, default, default, default);
        cut.Find("[data-testid='agent-studio-error']").TextContent.Should().Contain("comentário");
    }

    /// <summary>
    /// Recusa com comentário chama o POST de reject.
    /// </summary>
    [Fact]
    public async Task Page_WhenRejectWithComment_ShouldCallReject()
    {
        var workspaceId = Guid.NewGuid();
        var pending = SamplePending(workspaceId);
        ArrangeStudio(workspaceId, pending: [pending]);
        _agentsClient.RejectProposalAsync(pending.ProposalId, workspaceId, "fora do briefing", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<AgentProposalDecisionDto>.Success(
                SampleDecision(pending, ProposalStatus.Rejected, "fora do briefing"))));

        var cut = Render<AgentStudioPage>(p => p.Add(x => x.WorkspaceId, workspaceId));
        cut.WaitForAssertion(() => cut.Find("[data-testid='agent-studio-reject-comment']").Should().NotBeNull());

        await cut.Find("[data-testid='agent-studio-reject-comment']").ChangeAsync("fora do briefing");
        await cut.Find("[data-testid='agent-studio-reject']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await _agentsClient.Received(1).RejectProposalAsync(
            pending.ProposalId,
            workspaceId,
            "fora do briefing",
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Aprovar chama o POST e some a pendente depois de recarregar.
    /// </summary>
    [Fact]
    public async Task Page_WhenApprove_ShouldCallApproveAndReloadPending()
    {
        var workspaceId = Guid.NewGuid();
        var pending = SamplePending(workspaceId);
        ArrangeStudio(workspaceId, pending: [pending]);
        _agentsClient.ApproveProposalAsync(pending.ProposalId, workspaceId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<AgentProposalDecisionDto>.Success(
                SampleDecision(pending, ProposalStatus.Approved, null))));

        var cut = Render<AgentStudioPage>(p => p.Add(x => x.WorkspaceId, workspaceId));
        cut.WaitForAssertion(() => cut.Find("[data-testid='agent-studio-approve']").Should().NotBeNull());

        _agentsClient.ListPendingProposalsAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<PendingAgentProposalDto>>.Success([])));

        await cut.Find("[data-testid='agent-studio-approve']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await _agentsClient.Received(1).ApproveProposalAsync(
            pending.ProposalId,
            workspaceId,
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
        cut.WaitForAssertion(() => cut.FindAll("[data-testid='agent-studio-pending']").Count.Should().Be(0));
    }

    /// <summary>
    /// Enfileirar com cota estourada mostra o código estável.
    /// </summary>
    [Fact]
    public async Task Page_WhenEnqueueQuotaExceeded_ShouldShowErrorCode()
    {
        var workspaceId = Guid.NewGuid();
        ArrangeStudio(workspaceId);
        _agentsClient.EnqueueAgentRunAsync(
                workspaceId,
                Arg.Any<AgentKind>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EnqueueAgentRunDto>.Failure(AgentsErrors.QuotaExceeded)));

        var cut = Render<AgentStudioPage>(p => p.Add(x => x.WorkspaceId, workspaceId));
        cut.WaitForAssertion(() => cut.Find("[data-testid='agent-studio-enqueue']").Should().NotBeNull());

        await cut.Find("[data-testid='agent-studio-enqueue']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.WaitForAssertion(() =>
        {
            var alert = cut.Find("[data-testid='agent-studio-error']").TextContent;
            alert.Should().Contain(AgentsErrors.QuotaExceeded.Code);
            alert.Should().Contain(AgentsErrors.QuotaExceeded.Description);
        });
    }

    /// <summary>
    /// Handoff stale aparece na seção de handoffs.
    /// </summary>
    [Fact]
    public void Page_WhenHandoffStale_ShouldShowStaleDestination()
    {
        var workspaceId = Guid.NewGuid();
        ArrangeStudio(
            workspaceId,
            handoffs: new AgentHandoffsDto(
                workspaceId,
                [],
                [],
                [
                    new AgentHandoffDestinationDto(
                        AgentKind.PaidMeta,
                        AgentHandoffUiState.Stale,
                        Guid.NewGuid(),
                        Guid.NewGuid(),
                        AgentKind.Strategist,
                        HandoffStatus.Stale,
                        DateTime.UtcNow),
                ]));

        var cut = Render<AgentStudioPage>(p => p.Add(x => x.WorkspaceId, workspaceId));

        cut.WaitForAssertion(() =>
        {
            var stale = cut.Find("[data-testid='agent-studio-handoff-stale']");
            stale.TextContent.Should().Contain("PaidMeta");
            stale.TextContent.Should().Contain("Stale");
        });
    }

    private void ArrangeStudio(
        Guid workspaceId,
        bool dossierMissing = false,
        IReadOnlyList<AgentRunDto>? runs = null,
        IReadOnlyList<PendingAgentProposalDto>? pending = null,
        AgentHandoffsDto? handoffs = null)
    {
        if (dossierMissing)
        {
            _agentsClient.GetClientDossierAsync(workspaceId, Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(Result<ClientDossierDto>.Failure(AgentsErrors.DossierNotFound)));
        }
        else
        {
            _agentsClient.GetClientDossierAsync(workspaceId, Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(Result<ClientDossierDto>.Success(SampleDossier(workspaceId))));
        }

        var listed = runs ?? [];
        _agentsClient.ListAgentRunsAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<AgentRunDto>>.Success(listed)));
        foreach (var run in listed)
        {
            _agentsClient.GetAgentRunAsync(run.RunId, workspaceId, Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(Result<AgentRunDto>.Success(run)));
        }
        _agentsClient.ListPendingProposalsAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<PendingAgentProposalDto>>.Success(pending ?? [])));
        _agentsClient.GetHandoffsAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<AgentHandoffsDto>.Success(
                handoffs ?? new AgentHandoffsDto(workspaceId, [], [], []))));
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
            [AcquisitionChannel.MetaAds],
            new DossierMarketDto("Brasil", "São Paulo"),
            new DossierRestrictionsDto([], [], []),
            []);

    private static AgentRunDto SampleRun(Guid workspaceId, AgentRunStatus status, string? failureCode) =>
        new(
            Guid.NewGuid(),
            workspaceId,
            AgentKind.Seo,
            status,
            1,
            failureCode,
            failureCode is null ? null : AgentsErrors.ProposalInvalid.Description,
            "studio:1",
            $"{workspaceId:D}:Seo:studio:1",
            Guid.NewGuid(),
            DateTime.UtcNow,
            null);

    private static PendingAgentProposalDto SamplePending(Guid workspaceId) =>
        new(
            Guid.NewGuid(),
            workspaceId,
            AgentKind.Seo,
            Guid.NewGuid(),
            1,
            ProposalStatus.PendingApproval,
            """{"schema":"agents.fake.v1"}""");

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
}
