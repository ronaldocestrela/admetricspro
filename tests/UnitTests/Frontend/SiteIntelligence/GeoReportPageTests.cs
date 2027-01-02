using Agents.Application.Dossiers.DTOs;
using Agents.Application.Proposals.DTOs;
using Agents.Application.Runs.DTOs;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using SiteIntelligence.Contracts.Reports;
using SiteIntelligence.Domain;
using Tenants.Application.Auth.DTOs;
using UnitTests.Frontend.Common;
using WebApp.Components.Pages.SiteIntelligence;
using WebApp.Services.Agents;
using WebApp.Services.SiteIntelligence;

namespace UnitTests.Frontend.SiteIntelligence;

/// <summary>
/// Testes bUnit da página de relatórios no kind GEO.
/// Os clientes HTTP são substitutos. Nenhum teste instancia <c>DbContext</c>.
/// </summary>
public sealed class GeoReportPageTests : BunitTestBase
{
    private readonly IAgentsClient _agentsClient = Substitute.For<IAgentsClient>();
    private readonly ISiteReportsClient _siteReportsClient = Substitute.For<ISiteReportsClient>();

    /// <summary>
    /// Registra os substitutos e autentica a sessão do layout.
    /// </summary>
    public GeoReportPageTests()
    {
        Services.AddSingleton(_agentsClient);
        Services.AddSingleton(_siteReportsClient);
        TenantSessionStateProvider.SetSession(new AuthenticatedTenantUserDto(
            "token-geo",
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
        NavigateToGeo();
        var cut = Render<SiteReportPage>();

        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='geo-report-select-workspace']").Should().NotBeNull());
        _agentsClient.DidNotReceiveWithAnyArgs().GetClientDossierAsync(default, default);
        _siteReportsClient.DidNotReceiveWithAnyArgs().ListSiteReportsAsync(default, default!, default);
    }

    /// <summary>
    /// Dossiê ausente mostra o estado vazio, o atalho do formulário e desliga gerar.
    /// </summary>
    [Fact]
    public void Page_WhenDossierMissing_ShouldShowEmptyStateAndDisableGenerate()
    {
        var workspaceId = Guid.NewGuid();
        ArrangePage(workspaceId, dossierMissing: true);

        var cut = RenderGeo(workspaceId);

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='geo-report-dossier-missing']").Should().NotBeNull();
            var link = cut.Find("[data-testid='geo-report-dossier-link']");
            link.GetAttribute("href").Should().Contain($"/workspaces/{workspaceId}/agents/dossier");
            cut.Find("[data-testid='geo-report-generate']").HasAttribute("disabled").Should().BeTrue();
        });
    }

    /// <summary>
    /// Lista vazia convida a gerar o primeiro relatório GEO.
    /// </summary>
    [Fact]
    public void Page_WhenNoReports_ShouldInviteFirstGeneration()
    {
        var workspaceId = Guid.NewGuid();
        ArrangePage(workspaceId);

        var cut = RenderGeo(workspaceId);

        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='geo-report-empty']").TextContent.Should().Contain("Gerar"));
        _siteReportsClient.Received(1).ListSiteReportsAsync(workspaceId, "Geo", Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// llms.txt ausente aparece como achado Medium, com código, evidência e recomendação.
    /// </summary>
    [Fact]
    public void Page_WhenLlmsTxtMissing_ShouldShowMediumFinding()
    {
        var workspaceId = Guid.NewGuid();
        var report = SampleReport(
            workspaceId,
            findings:
            [
                Finding(
                    "Geo.LlmsTxtMissing",
                    "Medium",
                    "O arquivo llms.txt não foi encontrado na raiz do site.",
                    "Publicar llms.txt na raiz descrevendo a marca e a oferta."),
            ]);
        ArrangePage(workspaceId, reports: [report]);

        var cut = RenderGeo(workspaceId);

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='geo-report-findings']").Should().NotBeNull();
            AssertSeverity(
                cut,
                "Medium",
                "Geo.LlmsTxtMissing",
                "O arquivo llms.txt não foi encontrado na raiz do site.",
                "Publicar llms.txt na raiz descrevendo a marca e a oferta.");
            cut.FindAll("[data-testid='geo-report-error']").Count.Should().Be(0);
        });
    }

    /// <summary>
    /// Crawler de IA bloqueado aparece como Info e não vira erro da tela.
    /// </summary>
    [Fact]
    public void Page_WhenAiCrawlerBlocked_ShouldShowInfoFindingWithoutScreenError()
    {
        var workspaceId = Guid.NewGuid();
        var report = SampleReport(
            workspaceId,
            findings:
            [
                Finding(
                    "Geo.AiCrawlerBlocked",
                    "Info",
                    "O robots.txt bloqueia o crawler de IA GPTBot na raiz.",
                    "Decidir conscientemente se este crawler de IA deve acessar o site."),
            ]);
        ArrangePage(workspaceId, reports: [report]);

        var cut = RenderGeo(workspaceId);

        cut.WaitForAssertion(() =>
        {
            AssertSeverity(
                cut,
                "Info",
                "Geo.AiCrawlerBlocked",
                "O robots.txt bloqueia o crawler de IA GPTBot na raiz.",
                "Decidir conscientemente se este crawler de IA deve acessar o site.");
            cut.FindAll("[data-testid='geo-report-error']").Count.Should().Be(0);
            cut.Markup.Should().NotContain("alert-danger");
        });
    }

    /// <summary>
    /// Relatório GEO não mostra a seção de velocidade.
    /// </summary>
    [Fact]
    public void Page_WhenGeoReport_ShouldOmitSpeedSection()
    {
        var workspaceId = Guid.NewGuid();
        ArrangePage(workspaceId, reports: [SampleReport(workspaceId)]);

        var cut = RenderGeo(workspaceId);

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='geo-report-findings']").Should().NotBeNull();
            cut.FindAll("[data-testid='geo-report-speed']").Count.Should().Be(0);
            cut.FindAll("[data-testid='seo-report-speed']").Count.Should().Be(0);
        });
    }

    /// <summary>
    /// Aviso de síntese indisponível aparece e os achados permanecem.
    /// </summary>
    [Fact]
    public void Page_WhenSummaryUnavailable_ShouldShowWarningAndKeepFindings()
    {
        var workspaceId = Guid.NewGuid();
        var report = SampleReport(workspaceId) with
        {
            Summary = null,
            Warnings = [SiteIntelligenceErrors.SummaryUnavailable.Code],
            Actions = [],
        };
        ArrangePage(workspaceId, reports: [report]);

        var cut = RenderGeo(workspaceId);

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='geo-report-summary-unavailable']").TextContent
                .Should().Contain(SiteIntelligenceErrors.SummaryUnavailable.Code);
            cut.Find("[data-testid='geo-report-findings']").TextContent.Should().Contain("Geo.LlmsTxtMissing");
        });
    }

    /// <summary>
    /// Com dois relatórios GEO a página oferece o seletor e mostra o diff.
    /// </summary>
    [Fact]
    public async Task Page_WhenPreviousReportSelected_ShouldShowFindingDiff()
    {
        var workspaceId = Guid.NewGuid();
        var current = SampleReport(workspaceId);
        var previous = SampleReport(workspaceId) with
        {
            CreatedAtUtc = new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Utc),
        };
        ArrangePage(workspaceId, reports: [current, previous]);
        _siteReportsClient.GetSiteReportDiffAsync(current.Id, previous.Id, workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<SiteReportDiffDto>.Success(new SiteReportDiffDto(
                current.Id,
                previous.Id,
                workspaceId,
                "Geo",
                [Finding("Geo.FaqMissing", "Medium", "Sem FAQ.", "Incluir perguntas frequentes.")],
                [Finding("Geo.LlmsTxtMissing", "Medium", "Sem llms.txt.", "Publicar llms.txt.")],
                [new SiteReportFindingSeverityChangeDto(Guid.NewGuid(), "Geo.BrandInconsistent", "https://cliente.example/", "Low", "High", "Marca divergente.", "Alinhar a marca.")]))));

        var cut = RenderGeo(workspaceId);
        cut.WaitForAssertion(() => cut.Find("[data-testid='geo-report-against']").Should().NotBeNull());

        await cut.Find("[data-testid='geo-report-against']").ChangeAsync(previous.Id.ToString());

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='geo-report-diff-entered']").TextContent.Should().Contain("Geo.FaqMissing");
            cut.Find("[data-testid='geo-report-diff-exited']").TextContent.Should().Contain("Geo.LlmsTxtMissing");
            cut.Find("[data-testid='geo-report-diff-severity']").TextContent.Should().Contain("Geo.BrandInconsistent");
        });
    }

    /// <summary>
    /// Site limpo é estado válido, sem tratar a lista vazia como erro.
    /// </summary>
    [Fact]
    public void Page_WhenSiteClean_ShouldShowCleanStateWithoutError()
    {
        var workspaceId = Guid.NewGuid();
        var report = SampleReport(workspaceId, findings: []) with { Summary = "Nenhum achado nesta amostra." };
        ArrangePage(workspaceId, reports: [report]);

        var cut = RenderGeo(workspaceId);

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='geo-report-clean']").Should().NotBeNull();
            cut.FindAll("[data-testid='geo-report-error']").Count.Should().Be(0);
        });
    }

    /// <summary>
    /// Gerar relatório enfileira Geo com hash da versão do dossiê e acompanha o runId.
    /// </summary>
    [Fact]
    public async Task Page_WhenGenerate_ShouldEnqueueGeoAndTrackRunId()
    {
        var workspaceId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        ArrangePage(workspaceId);
        _agentsClient.EnqueueAgentRunAsync(
                workspaceId,
                AgentKind.Geo,
                "geo-v1",
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EnqueueAgentRunDto>.Success(
                new EnqueueAgentRunDto(runId, AgentRunStatus.Queued, 1))));
        _agentsClient.GetAgentRunAsync(runId, workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<AgentRunDto>.Success(SampleRun(workspaceId, runId, AgentRunStatus.Queued, null))));

        var cut = RenderGeo(workspaceId);
        cut.WaitForAssertion(() => cut.Find("[data-testid='geo-report-generate']").Should().NotBeNull());

        await cut.Find("[data-testid='geo-report-generate']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await _agentsClient.Received(1).EnqueueAgentRunAsync(
            workspaceId,
            AgentKind.Geo,
            "geo-v1",
            Arg.Any<Guid?>(),
            Arg.Any<CancellationToken>());
        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='geo-report-run']").Should().NotBeNull();
            cut.Find("[data-testid='agent-run-status']").Should().NotBeNull();
            cut.Find("[data-testid='geo-report-run']").TextContent.Should().Contain(runId.ToString());
        });
    }

    /// <summary>
    /// Corrida falha mostra o código estável e permite nova tentativa.
    /// </summary>
    [Fact]
    public async Task Page_WhenRunFailed_ShouldShowFailureCodeAndAllowRetry()
    {
        var workspaceId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        ArrangePage(workspaceId);
        _agentsClient.EnqueueAgentRunAsync(
                workspaceId,
                AgentKind.Geo,
                "geo-v1",
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EnqueueAgentRunDto>.Success(
                new EnqueueAgentRunDto(runId, AgentRunStatus.Queued, 1))));
        _agentsClient.GetAgentRunAsync(runId, workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<AgentRunDto>.Success(
                SampleRun(workspaceId, runId, AgentRunStatus.Failed, SiteIntelligenceErrors.UrlUnreachable.Code))));

        var cut = RenderGeo(workspaceId);
        cut.WaitForAssertion(() => cut.Find("[data-testid='geo-report-generate']").Should().NotBeNull());

        await cut.Find("[data-testid='geo-report-generate']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='geo-report-run']").TextContent.Should().Contain(SiteIntelligenceErrors.UrlUnreachable.Code);
            cut.Find("[data-testid='geo-report-generate']").HasAttribute("disabled").Should().BeFalse();
        });
    }

    /// <summary>
    /// Relatório com PDF disponível baixa pela API.
    /// </summary>
    [Fact]
    public async Task Page_WhenPdfAvailable_ShouldDownloadPdf()
    {
        var workspaceId = Guid.NewGuid();
        var report = SampleReport(workspaceId) with { PdfAvailable = true };
        ArrangePage(workspaceId, reports: [report]);
        _siteReportsClient.DownloadSiteReportPdfAsync(report.Id, workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<byte[]>.Success("%PDF-1.4"u8.ToArray())));

        var cut = RenderGeo(workspaceId);
        cut.WaitForAssertion(() => cut.Find("[data-testid='geo-report-pdf']").Should().NotBeNull());

        await cut.Find("[data-testid='geo-report-pdf']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await _siteReportsClient.Received(1).DownloadSiteReportPdfAsync(
            report.Id,
            workspaceId,
            Arg.Any<CancellationToken>());
        JSInterop.VerifyInvoke("fileDownload.downloadBase64");
    }

    /// <summary>
    /// Falhas estáveis do enqueue aparecem com o código da API.
    /// </summary>
    [Theory]
    [InlineData("Agents.AgentDisabled")]
    [InlineData("Agents.DossierNotFound")]
    [InlineData("Agents.QuotaExceeded")]
    [InlineData("Agents.RunInProgress")]
    [InlineData("Auth.Forbidden")]
    public async Task Page_WhenEnqueueFails_ShouldShowApiErrorCode(string code)
    {
        var workspaceId = Guid.NewGuid();
        ArrangePage(workspaceId);
        var error = code switch
        {
            "Agents.AgentDisabled" => AgentsErrors.AgentDisabled,
            "Agents.DossierNotFound" => AgentsErrors.DossierNotFound,
            "Agents.QuotaExceeded" => AgentsErrors.QuotaExceeded,
            "Agents.RunInProgress" => AgentsErrors.RunInProgress(Guid.NewGuid()),
            _ => Error.Forbidden("Auth.Forbidden", "Usuário não possui a permissão requerida: agents.runs.write."),
        };
        _agentsClient.EnqueueAgentRunAsync(
                workspaceId,
                AgentKind.Geo,
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EnqueueAgentRunDto>.Failure(error)));

        var cut = RenderGeo(workspaceId);
        cut.WaitForAssertion(() => cut.Find("[data-testid='geo-report-generate']").Should().NotBeNull());

        await cut.Find("[data-testid='geo-report-generate']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='geo-report-error']").TextContent.Should().Contain(code));
    }

    /// <summary>
    /// Proposta GEO pendente aponta para o estúdio.
    /// </summary>
    [Fact]
    public void Page_WhenGeoProposalPending_ShouldLinkToStudio()
    {
        var workspaceId = Guid.NewGuid();
        ArrangePage(workspaceId, reports: [SampleReport(workspaceId)]);
        _agentsClient.ListPendingProposalsAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<PendingAgentProposalDto>>.Success(
            [
                new PendingAgentProposalDto(
                    Guid.NewGuid(),
                    workspaceId,
                    AgentKind.Geo,
                    Guid.NewGuid(),
                    1,
                    ProposalStatus.PendingApproval,
                    """{"schema":"siteintel.report.v1","kind":"Geo"}"""),
            ])));

        var cut = RenderGeo(workspaceId);

        cut.WaitForAssertion(() =>
        {
            var pending = cut.Find("[data-testid='geo-report-pending-proposal']");
            pending.TextContent.Should().Contain("GEO");
            pending.QuerySelector("a")!.GetAttribute("href").Should().Contain($"/workspaces/{workspaceId}/agents");
        });
    }

    private IRenderedComponent<SiteReportPage> RenderGeo(Guid workspaceId)
    {
        NavigateToGeo(workspaceId);
        return Render<SiteReportPage>(p => p.Add(x => x.WorkspaceId, workspaceId));
    }

    private void NavigateToGeo(Guid? workspaceId = null)
    {
        var nav = Services.GetRequiredService<NavigationManager>();
        var path = workspaceId is Guid id
            ? $"http://localhost/workspaces/{id}/site-reports/geo"
            : "http://localhost/site-reports/geo";
        nav.NavigateTo(path);
    }

    private void ArrangePage(
        Guid workspaceId,
        bool dossierMissing = false,
        IReadOnlyList<SiteReportDto>? reports = null)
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

        var listed = reports ?? [];
        _siteReportsClient.ListSiteReportsAsync(workspaceId, "Geo", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<SiteReportDto>>.Success(listed)));
        foreach (var report in listed)
        {
            _siteReportsClient.GetSiteReportAsync(report.Id, workspaceId, Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(Result<SiteReportDto>.Success(report)));
        }

        _agentsClient.ListPendingProposalsAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<PendingAgentProposalDto>>.Success([])));
    }

    private static void AssertSeverity(
        IRenderedComponent<SiteReportPage> cut,
        string severity,
        string code,
        string evidence,
        string recommendation)
    {
        var group = cut.Find($"[data-testid='geo-report-severity-{severity}']");
        group.TextContent.Should().Contain(code);
        group.TextContent.Should().Contain(evidence);
        group.TextContent.Should().Contain(recommendation);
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

    private static AgentRunDto SampleRun(Guid workspaceId, Guid runId, AgentRunStatus status, string? failureCode) =>
        new(
            runId,
            workspaceId,
            AgentKind.Geo,
            status,
            1,
            failureCode,
            failureCode is null ? null : SiteIntelligenceErrors.UrlUnreachable.Description,
            "geo-v1",
            $"{workspaceId:D}:Geo:geo-v1",
            Guid.NewGuid(),
            DateTime.UtcNow,
            null);

    private static SiteReportDto SampleReport(
        Guid workspaceId,
        IReadOnlyList<SiteFindingDto>? findings = null) =>
        new(
            Guid.NewGuid(),
            workspaceId,
            "Geo",
            "Recorded",
            Guid.NewGuid(),
            3,
            true,
            new DateTime(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc),
            "O site ainda não publica llms.txt.",
            [],
            [new SiteReportActionDto("Geo.LlmsTxtMissing", "Low", "High")],
            findings ?? [Finding("Geo.LlmsTxtMissing", "Medium", "O arquivo llms.txt não foi encontrado na raiz do site.", "Publicar llms.txt na raiz descrevendo a marca e a oferta.")],
            new SiteReportSpeedDto("NotMeasured", "MissingApiKey", null, null, null),
            false);

    private static SiteFindingDto Finding(string code, string severity, string evidence, string recommendation) =>
        new(Guid.NewGuid(), code, severity, "https://cliente.example/", evidence, recommendation);
}
