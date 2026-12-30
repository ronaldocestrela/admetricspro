using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Domain;

/// <summary>
/// Testes unitários do diff de achados entre dois relatórios (Subfase 7.1).
/// </summary>
public sealed class SiteReportDiffTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid OtherWorkspaceId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    /// <summary>
    /// Achado que saiu, que entrou e severidade que mudou aparecem nas três listas.
    /// </summary>
    [Fact]
    public void Compare_QuandoAchadosMudam_DeveClassificarSaiuEntrouESeveridade()
    {
        var exited = Finding("Seo.TitleMissing", SiteFindingSeverity.High, "https://cliente.example/");
        var entered = Finding("Seo.MetaDescriptionMissing", SiteFindingSeverity.Medium, "https://cliente.example/");
        var previousSeverity = Finding("Seo.H1Missing", SiteFindingSeverity.Low, "https://cliente.example/oferta");
        var currentSeverity = Finding("Seo.H1Missing", SiteFindingSeverity.High, "https://cliente.example/oferta");
        var against = Report(WorkspaceId, SiteReportKind.Seo, [exited, previousSeverity]);
        var current = Report(WorkspaceId, SiteReportKind.Seo, [entered, currentSeverity]);

        var result = SiteReportDiff.Compare(current, against);

        result.IsSuccess.Should().BeTrue();
        result.Value.ReportId.Should().Be(current.Id);
        result.Value.AgainstReportId.Should().Be(against.Id);
        result.Value.WorkspaceId.Should().Be(WorkspaceId);
        result.Value.Kind.Should().Be(SiteReportKind.Seo);
        result.Value.Entered.Should().ContainSingle(item => item.Code == "Seo.MetaDescriptionMissing");
        result.Value.Exited.Should().ContainSingle(item => item.Code == "Seo.TitleMissing");
        result.Value.SeverityChanged.Should().ContainSingle(item =>
            item.Finding.Code == "Seo.H1Missing"
            && item.PreviousSeverity == SiteFindingSeverity.Low
            && item.Finding.Severity == SiteFindingSeverity.High);
    }

    /// <summary>
    /// Site limpo contra relatório com achados coloca todos em entered ou exited.
    /// </summary>
    [Fact]
    public void Compare_QuandoUmLadoEstaLimpo_DeveMoverTodosOsAchados()
    {
        var finding = Finding("Seo.TitleMissing", SiteFindingSeverity.High, "https://cliente.example/");
        var clean = Report(WorkspaceId, SiteReportKind.Seo, []);
        var dirty = Report(WorkspaceId, SiteReportKind.Seo, [finding]);

        var entered = SiteReportDiff.Compare(dirty, clean);
        var exited = SiteReportDiff.Compare(clean, dirty);

        entered.IsSuccess.Should().BeTrue();
        entered.Value.Entered.Should().ContainSingle(item => item.Code == "Seo.TitleMissing");
        entered.Value.Exited.Should().BeEmpty();
        entered.Value.SeverityChanged.Should().BeEmpty();
        exited.IsSuccess.Should().BeTrue();
        exited.Value.Exited.Should().ContainSingle(item => item.Code == "Seo.TitleMissing");
        exited.Value.Entered.Should().BeEmpty();
    }

    /// <summary>
    /// Mudança só de evidência, com a mesma severidade, não entra nas três listas.
    /// </summary>
    [Fact]
    public void Compare_QuandoSoEvidenciaMuda_NaoDeveClassificar()
    {
        var against = Report(
            WorkspaceId,
            SiteReportKind.Seo,
            [Finding("Seo.TitleMissing", SiteFindingSeverity.High, "https://cliente.example/", "Title ausente.")]);
        var current = Report(
            WorkspaceId,
            SiteReportKind.Seo,
            [Finding("Seo.TitleMissing", SiteFindingSeverity.High, "https://cliente.example/", "Title continua ausente.")]);

        var result = SiteReportDiff.Compare(current, against);

        result.IsSuccess.Should().BeTrue();
        result.Value.Entered.Should().BeEmpty();
        result.Value.Exited.Should().BeEmpty();
        result.Value.SeverityChanged.Should().BeEmpty();
    }

    /// <summary>
    /// Pares repetidos de código e URL casam pela ordem de aparição.
    /// </summary>
    [Fact]
    public void Compare_QuandoParSeRepete_DeveCasarPelaOrdem()
    {
        var firstAgainst = Finding("Seo.ImageAltMissing", SiteFindingSeverity.Low, "https://cliente.example/");
        var secondAgainst = Finding("Seo.ImageAltMissing", SiteFindingSeverity.Medium, "https://cliente.example/");
        var firstCurrent = Finding("Seo.ImageAltMissing", SiteFindingSeverity.High, "https://cliente.example/");
        var against = Report(WorkspaceId, SiteReportKind.Seo, [firstAgainst, secondAgainst]);
        var current = Report(WorkspaceId, SiteReportKind.Seo, [firstCurrent]);

        var result = SiteReportDiff.Compare(current, against);

        result.IsSuccess.Should().BeTrue();
        result.Value.SeverityChanged.Should().ContainSingle(item =>
            item.PreviousSeverity == SiteFindingSeverity.Low
            && item.Finding.Severity == SiteFindingSeverity.High);
        result.Value.Exited.Should().ContainSingle(item => item.Severity == SiteFindingSeverity.Medium);
        result.Value.Entered.Should().BeEmpty();
    }

    /// <summary>
    /// URL nula identifica achado do site e casa com outra URL nula do mesmo código.
    /// </summary>
    [Fact]
    public void Compare_QuandoUrlNula_DeveCasarAchadoDoSite()
    {
        var against = Report(WorkspaceId, SiteReportKind.Seo, [Finding("Seo.SitemapMissing", SiteFindingSeverity.High, url: null)]);
        var current = Report(WorkspaceId, SiteReportKind.Seo, [Finding("Seo.SitemapMissing", SiteFindingSeverity.Medium, url: null)]);

        var result = SiteReportDiff.Compare(current, against);

        result.IsSuccess.Should().BeTrue();
        result.Value.SeverityChanged.Should().ContainSingle(item => item.Finding.Url == null);
        result.Value.Entered.Should().BeEmpty();
        result.Value.Exited.Should().BeEmpty();
    }

    /// <summary>
    /// Comparar o relatório consigo mesmo devolve as três listas vazias.
    /// </summary>
    [Fact]
    public void Compare_QuandoMesmoRelatorio_DeveDevolverListasVazias()
    {
        var finding = Finding("Seo.TitleMissing", SiteFindingSeverity.High, "https://cliente.example/");
        var report = Report(WorkspaceId, SiteReportKind.Seo, [finding]);

        var result = SiteReportDiff.Compare(report, report);

        result.IsSuccess.Should().BeTrue();
        result.Value.Entered.Should().BeEmpty();
        result.Value.Exited.Should().BeEmpty();
        result.Value.SeverityChanged.Should().BeEmpty();
    }

    /// <summary>
    /// Kinds diferentes falham com validação.
    /// </summary>
    [Fact]
    public void Compare_QuandoKindsDiferentes_DeveRetornarReportInvalid()
    {
        var seo = Report(WorkspaceId, SiteReportKind.Seo, []);
        var geo = Report(WorkspaceId, SiteReportKind.Geo, []);

        var result = SiteReportDiff.Compare(seo, geo);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Workspaces diferentes falham com validação no domínio.
    /// </summary>
    [Fact]
    public void Compare_QuandoWorkspacesDiferentes_DeveRetornarReportInvalid()
    {
        var current = Report(WorkspaceId, SiteReportKind.Seo, []);
        var against = Report(OtherWorkspaceId, SiteReportKind.Seo, []);

        var result = SiteReportDiff.Compare(current, against);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
    }

    /// <summary>
    /// Relatório nulo falha com validação.
    /// </summary>
    [Fact]
    public void Compare_QuandoRelatorioNulo_DeveRetornarReportInvalid()
    {
        var report = Report(WorkspaceId, SiteReportKind.Seo, []);

        SiteReportDiff.Compare(null!, report).Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
        SiteReportDiff.Compare(report, null!).Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
    }

    private static SiteReport Report(Guid workspaceId, SiteReportKind kind, IReadOnlyList<SiteFinding> findings) =>
        SiteReport.Create(workspaceId, kind, pagesCrawled: 1, crawlRan: true, findings).Value;

    private static SiteFinding Finding(
        string code,
        SiteFindingSeverity severity,
        string? url,
        string evidence = "Evidência do achado.") =>
        SiteFinding.Create(code, severity, url, evidence, "Corrigir o achado.").Value;
}
