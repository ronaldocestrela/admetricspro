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
using SiteIntelligence.Contracts.Reports;
using SiteIntelligence.Domain;
using Tenants.Application.Auth.DTOs;
using UnitTests.Frontend.Common;
using WebApp.Components.Pages.SiteIntelligence;
using WebApp.Services.Agents;
using WebApp.Services.SiteIntelligence;

namespace UnitTests.Frontend.SiteIntelligence;

/// <summary>
/// Testes bUnit da página de relatórios no kind SEO.
/// Os clientes HTTP são substitutos. Nenhum teste instancia <c>DbContext</c>.
/// </summary>
public sealed class SeoReportPageTests : BunitTestBase
{
    private readonly IAgentsClient _agentsClient = Substitute.For<IAgentsClient>();
    private readonly ISiteReportsClient _siteReportsClient = Substitute.For<ISiteReportsClient>();

    /// <summary>
    /// Registra os substitutos e autentica a sessão do layout.
    /// </summary>
    public SeoReportPageTests()
    {
        Services.AddSingleton(_agentsClient);
        Services.AddSingleton(_siteReportsClient);
        TenantSessionStateProvider.SetSession(new AuthenticatedTenantUserDto(
            "token-seo",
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
        var cut = Render<SiteReportPage>();

        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='seo-report-select-workspace']").Should().NotBeNull());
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

        var cut = Render<SiteReportPage>(p => p.Add(x => x.WorkspaceId, workspaceId));

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='seo-report-dossier-missing']").Should().NotBeNull();
            var link = cut.Find("[data-testid='seo-report-dossier-link']");
            link.GetAttribute("href").Should().Contain($"/workspaces/{workspaceId}/agents/dossier");
            cut.Find("[data-testid='seo-report-generate']").HasAttribute("disabled").Should().BeTrue();
        });
    }

    /// <summary>
    /// Lista vazia convida a gerar o primeiro relatório.
    /// </summary>
    [Fact]
    public void Page_WhenNoReports_ShouldInviteFirstGeneration()
    {
        var workspaceId = Guid.NewGuid();
        ArrangePage(workspaceId);

        var cut = Render<SiteReportPage>(p => p.Add(x => x.WorkspaceId, workspaceId));

        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='seo-report-empty']").TextContent.Should().Contain("Gerar"));
    }

    /// <summary>
    /// Achados aparecem agrupados por severidade, com código, evidência e recomendação.
    /// </summary>
    [Fact]
    public void Page_WhenFindingsExist_ShouldGroupBySeverity()
    {
        var workspaceId = Guid.NewGuid();
        var report = SampleReport(
            workspaceId,
            findings:
            [
                Finding("Seo.OfferNoIndex", "Critical", "A oferta está com noindex.", "Remover noindex da página de oferta."),
                Finding("Seo.TitleMissing", "High", "A home não declara a tag title.", "Incluir um title único."),
                Finding("Seo.ImageAltMissing", "Medium", "Há imagem sem alt.", "Descrever a imagem no atributo alt."),
                Finding("Seo.TitleTooLong", "Low", "O title passa de 60 caracteres.", "Encurtar o title."),
                Finding("Seo.RobotsDisallow", "Info", "robots.txt pulou uma URL.", "Revisar o Disallow."),
            ]);
        ArrangePage(workspaceId, reports: [report]);

        var cut = Render<SiteReportPage>(p => p.Add(x => x.WorkspaceId, workspaceId));

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='seo-report-findings']").Should().NotBeNull();
            AssertSeverity(cut, "Critical", "Seo.OfferNoIndex", "A oferta está com noindex.", "Remover noindex da página de oferta.");
            AssertSeverity(cut, "High", "Seo.TitleMissing", "A home não declara a tag title.", "Incluir um title único.");
            AssertSeverity(cut, "Medium", "Seo.ImageAltMissing", "Há imagem sem alt.", "Descrever a imagem no atributo alt.");
            AssertSeverity(cut, "Low", "Seo.TitleTooLong", "O title passa de 60 caracteres.", "Encurtar o title.");
            AssertSeverity(cut, "Info", "Seo.RobotsDisallow", "robots.txt pulou uma URL.", "Revisar o Disallow.");
        });
    }

    /// <summary>
    /// Velocidade sem chave PageSpeed mostra <c>NotMeasured</c>.
    /// </summary>
    [Fact]
    public void Page_WhenSpeedNotMeasured_ShouldShowNotMeasured()
    {
        var workspaceId = Guid.NewGuid();
        ArrangePage(workspaceId, reports: [SampleReport(workspaceId)]);

        var cut = Render<SiteReportPage>(p => p.Add(x => x.WorkspaceId, workspaceId));

        cut.WaitForAssertion(() =>
        {
            var speed = cut.Find("[data-testid='seo-report-speed']");
            speed.TextContent.Should().Contain("NotMeasured");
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

        var cut = Render<SiteReportPage>(p => p.Add(x => x.WorkspaceId, workspaceId));

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='seo-report-summary-unavailable']").TextContent
                .Should().Contain(SiteIntelligenceErrors.SummaryUnavailable.Code);
            cut.Find("[data-testid='seo-report-findings']").TextContent.Should().Contain("Seo.TitleMissing");
        });
    }

    /// <summary>
    /// Com dois relatórios a página oferece o seletor e mostra o diff.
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
                "Seo",
                [Finding("Seo.MetaDescriptionMissing", "Medium", "Sem description.", "Incluir description.")],
                [Finding("Seo.TitleMissing", "High", "Sem title.", "Incluir title.")],
                [new SiteReportFindingSeverityChangeDto(Guid.NewGuid(), "Seo.H1Missing", "https://cliente.example/", "Low", "High", "Sem h1.", "Incluir h1.")]))));

        var cut = Render<SiteReportPage>(p => p.Add(x => x.WorkspaceId, workspaceId));
        cut.WaitForAssertion(() => cut.Find("[data-testid='seo-report-against']").Should().NotBeNull());

        await cut.Find("[data-testid='seo-report-against']").ChangeAsync(previous.Id.ToString());

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='seo-report-diff-entered']").TextContent.Should().Contain("Seo.MetaDescriptionMissing");
            cut.Find("[data-testid='seo-report-diff-exited']").TextContent.Should().Contain("Seo.TitleMissing");
            cut.Find("[data-testid='seo-report-diff-severity']").TextContent.Should().Contain("Seo.H1Missing");
        });
        await _siteReportsClient.Received(1).GetSiteReportDiffAsync(
            current.Id,
            previous.Id,
            workspaceId,
            Arg.Any<CancellationToken>());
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

        var cut = Render<SiteReportPage>(p => p.Add(x => x.WorkspaceId, workspaceId));

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='seo-report-clean']").Should().NotBeNull();
            cut.FindAll("[data-testid='seo-report-error']").Count.Should().Be(0);
        });
    }

    /// <summary>
    /// Gerar relatório enfileira Seo com hash da versão do dossiê e acompanha o runId.
    /// </summary>
    [Fact]
    public async Task Page_WhenGenerate_ShouldEnqueueSeoAndTrackRunId()
    {
        var workspaceId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        ArrangePage(workspaceId);
        _agentsClient.EnqueueAgentRunAsync(
                workspaceId,
                AgentKind.Seo,
                "seo-v1",
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EnqueueAgentRunDto>.Success(
                new EnqueueAgentRunDto(runId, AgentRunStatus.Queued, 1))));
        _agentsClient.GetAgentRunAsync(runId, workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<AgentRunDto>.Success(SampleRun(workspaceId, runId, AgentRunStatus.Queued, null))));

        var cut = Render<SiteReportPage>(p => p.Add(x => x.WorkspaceId, workspaceId));
        cut.WaitForAssertion(() => cut.Find("[data-testid='seo-report-generate']").Should().NotBeNull());

        await cut.Find("[data-testid='seo-report-generate']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await _agentsClient.Received(1).EnqueueAgentRunAsync(
            workspaceId,
            AgentKind.Seo,
            "seo-v1",
            Arg.Any<Guid?>(),
            Arg.Any<CancellationToken>());
        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='seo-report-run']").Should().NotBeNull();
            cut.Find("[data-testid='agent-run-status']").Should().NotBeNull();
            cut.Find("[data-testid='seo-report-run']").TextContent.Should().Contain(runId.ToString());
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
                AgentKind.Seo,
                "seo-v1",
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EnqueueAgentRunDto>.Success(
                new EnqueueAgentRunDto(runId, AgentRunStatus.Queued, 1))));
        _agentsClient.GetAgentRunAsync(runId, workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<AgentRunDto>.Success(
                SampleRun(workspaceId, runId, AgentRunStatus.Failed, SiteIntelligenceErrors.UrlUnreachable.Code))));

        var cut = Render<SiteReportPage>(p => p.Add(x => x.WorkspaceId, workspaceId));
        cut.WaitForAssertion(() => cut.Find("[data-testid='seo-report-generate']").Should().NotBeNull());

        await cut.Find("[data-testid='seo-report-generate']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='seo-report-run']").TextContent.Should().Contain(SiteIntelligenceErrors.UrlUnreachable.Code);
            cut.Find("[data-testid='seo-report-generate']").HasAttribute("disabled").Should().BeFalse();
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

        var cut = Render<SiteReportPage>(p => p.Add(x => x.WorkspaceId, workspaceId));
        cut.WaitForAssertion(() => cut.Find("[data-testid='seo-report-pdf']").Should().NotBeNull());

        await cut.Find("[data-testid='seo-report-pdf']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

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
                AgentKind.Seo,
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<EnqueueAgentRunDto>.Failure(error)));

        var cut = Render<SiteReportPage>(p => p.Add(x => x.WorkspaceId, workspaceId));
        cut.WaitForAssertion(() => cut.Find("[data-testid='seo-report-generate']").Should().NotBeNull());

        await cut.Find("[data-testid='seo-report-generate']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='seo-report-error']").TextContent.Should().Contain(code));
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
        _siteReportsClient.ListSiteReportsAsync(workspaceId, "Seo", Arg.Any<CancellationToken>())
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
        var group = cut.Find($"[data-testid='seo-report-severity-{severity}']");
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
            AgentKind.Seo,
            status,
            1,
            failureCode,
            failureCode is null ? null : SiteIntelligenceErrors.UrlUnreachable.Description,
            "seo-v1",
            $"{workspaceId:D}:Seo:seo-v1",
            Guid.NewGuid(),
            DateTime.UtcNow,
            null);

    private static SiteReportDto SampleReport(
        Guid workspaceId,
        IReadOnlyList<SiteFindingDto>? findings = null) =>
        new(
            Guid.NewGuid(),
            workspaceId,
            "Seo",
            "Recorded",
            Guid.NewGuid(),
            3,
            true,
            new DateTime(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc),
            "Há title ausente na home.",
            [],
            [new SiteReportActionDto("Seo.TitleMissing", "Low", "High")],
            findings ?? [Finding("Seo.TitleMissing", "High", "A home não declara a tag title.", "Incluir um title único.")],
            new SiteReportSpeedDto("NotMeasured", "MissingApiKey", null, null, null),
            false);

    private static SiteFindingDto Finding(string code, string severity, string evidence, string recommendation) =>
        new(Guid.NewGuid(), code, severity, "https://cliente.example/", evidence, recommendation);
}
