using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Domain;

/// <summary>
/// Testes unitários da fábrica de <see cref="SiteReport"/>.
/// </summary>
public sealed class SiteReportTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");

    /// <summary>
    /// Valida que um relatório limpo, sem achado, é válido quando o crawl rodou em pelo menos uma página.
    /// </summary>
    [Theory]
    [InlineData(SiteReportKind.Seo)]
    [InlineData(SiteReportKind.Geo)]
    public void Create_SemAchadoAposCrawl_DeveSerValido(SiteReportKind kind)
    {
        var result = SiteReport.Create(WorkspaceId, kind, pagesCrawled: 1, crawlRan: true, findings: []);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().NotBe(Guid.Empty);
        result.Value.WorkspaceId.Should().Be(WorkspaceId);
        result.Value.Kind.Should().Be(kind);
        result.Value.PagesCrawled.Should().Be(1);
        result.Value.CrawlRan.Should().BeTrue();
        result.Value.Findings.Should().BeEmpty();
        result.Value.CreatedAtUtc.Kind.Should().Be(DateTimeKind.Utc);
    }

    /// <summary>
    /// Valida que um relatório ainda sem coleta aceita zero páginas e lista vazia.
    /// </summary>
    [Fact]
    public void Create_SemCrawl_DeveAceitarZeroPaginas()
    {
        var result = SiteReport.Create(WorkspaceId, SiteReportKind.Seo, pagesCrawled: 0, crawlRan: false, findings: []);

        result.IsSuccess.Should().BeTrue();
        result.Value.CrawlRan.Should().BeFalse();
        result.Value.PagesCrawled.Should().Be(0);
        result.Value.Findings.Should().BeEmpty();
    }

    /// <summary>
    /// Valida que o relatório guarda os achados informados.
    /// </summary>
    [Fact]
    public void Create_ComAchado_DeveGuardarColecao()
    {
        var finding = SiteFinding.Create(
            "Seo.TitleMissing",
            SiteFindingSeverity.High,
            "https://cliente.example/",
            "A home não declara a tag title.",
            "Incluir um title único com até 60 caracteres.").Value;

        var result = SiteReport.Create(WorkspaceId, SiteReportKind.Seo, pagesCrawled: 3, crawlRan: true, findings: [finding]);

        result.IsSuccess.Should().BeTrue();
        result.Value.Findings.Should().ContainSingle(item => item.Id == finding.Id);
        result.Value.Findings[0].Code.Should().Be("Seo.TitleMissing");
    }

    /// <summary>
    /// Valida que workspace vazio falha na fábrica.
    /// </summary>
    [Fact]
    public void Create_ComWorkspaceVazio_DeveRetornarWorkspaceRequired()
    {
        var result = SiteReport.Create(Guid.Empty, SiteReportKind.Seo, pagesCrawled: 1, crawlRan: true, findings: []);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.WorkspaceRequired.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Valida que kind fora de Seo e Geo falha na fábrica.
    /// </summary>
    [Fact]
    public void Create_ComKindDesconhecido_DeveRetornarReportInvalid()
    {
        var result = SiteReport.Create(WorkspaceId, (SiteReportKind)99, pagesCrawled: 1, crawlRan: true, findings: []);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Valida que crawl concluído exige pelo menos uma página.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_ComCrawlEPaginasInsuficientes_DeveRetornarReportInvalid(int pagesCrawled)
    {
        var result = SiteReport.Create(WorkspaceId, SiteReportKind.Geo, pagesCrawled, crawlRan: true, findings: []);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
    }

    /// <summary>
    /// Valida que páginas negativas falham mesmo sem crawl.
    /// </summary>
    [Fact]
    public void Create_ComPaginasNegativasSemCrawl_DeveRetornarReportInvalid()
    {
        var result = SiteReport.Create(WorkspaceId, SiteReportKind.Seo, pagesCrawled: -1, crawlRan: false, findings: []);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
    }

    /// <summary>
    /// Relatório nascido de corrida grava RunId e nasce Recorded.
    /// </summary>
    [Fact]
    public void Create_ComRunId_DeveNascerRecorded()
    {
        var runId = Guid.Parse("3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910");

        var result = SiteReport.Create(
            WorkspaceId,
            SiteReportKind.Seo,
            runId,
            pagesCrawled: 0,
            crawlRan: false,
            findings: []);

        result.IsSuccess.Should().BeTrue();
        result.Value.RunId.Should().Be(runId);
        result.Value.Status.Should().Be(SiteReportStatus.Recorded);
        result.Value.CrawlRan.Should().BeFalse();
        result.Value.PagesCrawled.Should().Be(0);
    }

    /// <summary>
    /// Fábrica de corrida recusa RunId vazio.
    /// </summary>
    [Fact]
    public void Create_ComRunIdVazio_DeveRetornarReportInvalid()
    {
        var result = SiteReport.Create(
            WorkspaceId,
            SiteReportKind.Geo,
            Guid.Empty,
            pagesCrawled: 0,
            crawlRan: false,
            findings: []);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Recorded pode passar a Linked.
    /// </summary>
    [Fact]
    public void MarkLinked_QuandoRecorded_DevePassarALinked()
    {
        var report = CreateForRun();

        var result = report.MarkLinked();

        result.IsSuccess.Should().BeTrue();
        report.Status.Should().Be(SiteReportStatus.Linked);
    }

    /// <summary>
    /// Recorded pode passar a Discarded.
    /// </summary>
    [Fact]
    public void MarkDiscarded_QuandoRecorded_DevePassarADiscarded()
    {
        var report = CreateForRun();

        var result = report.MarkDiscarded();

        result.IsSuccess.Should().BeTrue();
        report.Status.Should().Be(SiteReportStatus.Discarded);
    }

    /// <summary>
    /// Segunda transição a partir de Linked ou Discarded falha e conserva o status.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mark_QuandoJaTerminal_DeveRetornarReportInvalid(bool linked)
    {
        var report = CreateForRun();
        if (linked)
        {
            report.MarkLinked().IsSuccess.Should().BeTrue();
        }
        else
        {
            report.MarkDiscarded().IsSuccess.Should().BeTrue();
        }

        var expected = report.Status;
        report.MarkLinked().IsFailure.Should().BeTrue();
        report.MarkDiscarded().Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
        report.Status.Should().Be(expected);
    }

    /// <summary>
    /// Síntese válida grava sumário e ações sem criar achado novo.
    /// </summary>
    [Fact]
    public void ApplySynthesis_QuandoValida_DeveGuardarSumarioEAcoesSemNovoAchado()
    {
        var finding = TitleMissing();
        var report = SiteReport.Create(
            WorkspaceId,
            SiteReportKind.Seo,
            pagesCrawled: 1,
            crawlRan: true,
            findings: [finding]).Value;
        var action = SiteReportAction.Create(
            "Seo.TitleMissing",
            SiteReportActionLevel.Low,
            SiteReportActionLevel.High).Value;

        var result = report.ApplySynthesis(
            "A home perde indexação por title ausente.",
            [action],
            languageTokens: 120);

        result.IsSuccess.Should().BeTrue();
        report.Summary.Should().Be("A home perde indexação por title ausente.");
        report.Actions.Should().ContainSingle(item => item.FindingCode == "Seo.TitleMissing");
        report.Warnings.Should().BeEmpty();
        report.SynthesisLanguageTokens.Should().Be(120);
        report.Findings.Should().ContainSingle(item => item.Id == finding.Id);
    }

    /// <summary>
    /// Sumário acima do teto falha e não altera o relatório.
    /// </summary>
    [Fact]
    public void ApplySynthesis_QuandoSumarioAcimaDoTeto_DeveRetornarReportInvalid()
    {
        var report = SiteReport.Create(
            WorkspaceId,
            SiteReportKind.Seo,
            pagesCrawled: 1,
            crawlRan: true,
            findings: []).Value;

        var result = report.ApplySynthesis(new string('a', SiteIntelligenceLimits.MaxSummaryLength + 1), [], 10);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
        report.Summary.Should().BeNull();
        report.Actions.Should().BeEmpty();
    }

    /// <summary>
    /// Aviso de síntese indisponível convive com os achados determinísticos.
    /// </summary>
    [Fact]
    public void MarkSummaryUnavailable_DeveGuardarAvisoSemAlterarAchados()
    {
        var finding = TitleMissing();
        var report = SiteReport.Create(
            WorkspaceId,
            SiteReportKind.Seo,
            pagesCrawled: 1,
            crawlRan: true,
            findings: [finding]).Value;

        var result = report.MarkSummaryUnavailable(languageTokens: 0);

        result.IsSuccess.Should().BeTrue();
        report.Summary.Should().BeNull();
        report.Actions.Should().BeEmpty();
        report.Warnings.Should().ContainSingle(code => code == SiteIntelligenceErrors.SummaryUnavailable.Code);
        report.Findings.Should().ContainSingle(item => item.Id == finding.Id);
        report.SynthesisLanguageTokens.Should().Be(0);
    }

    /// <summary>
    /// Ação com código vazio ou nível desconhecido falha na fábrica.
    /// </summary>
    [Fact]
    public void SiteReportAction_QuandoContratoInvalido_DeveRetornarReportInvalid()
    {
        SiteReportAction.Create(" ", SiteReportActionLevel.Low, SiteReportActionLevel.High)
            .Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
        SiteReportAction.Create("Seo.TitleMissing", (SiteReportActionLevel)99, SiteReportActionLevel.High)
            .Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
    }

    /// <summary>
    /// Relatório novo nasce sem chave de PDF.
    /// </summary>
    [Fact]
    public void Create_DeveNascerSemPdfObjectKey()
    {
        var report = SiteReport.Create(
            WorkspaceId,
            SiteReportKind.Seo,
            pagesCrawled: 1,
            crawlRan: true,
            findings: []).Value;

        report.PdfObjectKey.Should().BeNull();
    }

    /// <summary>
    /// AssignPdfObjectKey grava a chave aparada.
    /// </summary>
    [Fact]
    public void AssignPdfObjectKey_QuandoChaveValida_DevePersistirChaveAparada()
    {
        var report = SiteReport.Create(
            WorkspaceId,
            SiteReportKind.Seo,
            pagesCrawled: 1,
            crawlRan: true,
            findings: []).Value;

        var result = report.AssignPdfObjectKey("  aaa/bbb/ccc.pdf  ");

        result.IsSuccess.Should().BeTrue();
        report.PdfObjectKey.Should().Be("aaa/bbb/ccc.pdf");
    }

    /// <summary>
    /// Chave vazia falha e não altera o relatório.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AssignPdfObjectKey_QuandoChaveVazia_DeveRetornarReportInvalid(string? key)
    {
        var report = SiteReport.Create(
            WorkspaceId,
            SiteReportKind.Seo,
            pagesCrawled: 1,
            crawlRan: true,
            findings: []).Value;

        var result = report.AssignPdfObjectKey(key);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
        report.PdfObjectKey.Should().BeNull();
    }

    private static SiteFinding TitleMissing() =>
        SiteFinding.Create(
            "Seo.TitleMissing",
            SiteFindingSeverity.High,
            "https://cliente.example/",
            "A home não declara a tag title.",
            "Incluir um title único com até 60 caracteres.").Value;

    private static SiteReport CreateForRun() =>
        SiteReport.Create(
            WorkspaceId,
            SiteReportKind.Seo,
            Guid.Parse("3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910"),
            pagesCrawled: 0,
            crawlRan: false,
            findings: []).Value;
}
