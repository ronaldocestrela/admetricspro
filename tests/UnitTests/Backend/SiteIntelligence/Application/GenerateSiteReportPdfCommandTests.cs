using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using NSubstitute;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Application.Reports;
using SiteIntelligence.Application.Reports.Commands.DiscardSiteReport;
using SiteIntelligence.Application.Reports.Commands.GenerateSiteReportPdf;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;
using Xunit;

namespace UnitTests.Backend.SiteIntelligence.Application;

/// <summary>
/// Testes da geração do PDF do relatório de site (Subfase 3.3).
/// </summary>
public sealed class GenerateSiteReportPdfCommandTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid OtherWorkspaceId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    private readonly InMemorySiteReportRepository _reports = new();
    private readonly ISiteIntelligenceUnitOfWork _unitOfWork = Substitute.For<ISiteIntelligenceUnitOfWork>();
    private readonly ISiteReportPdfGenerator _generator = Substitute.For<ISiteReportPdfGenerator>();
    private readonly IReportPdfStore _pdfStore = Substitute.For<IReportPdfStore>();

    /// <summary>
    /// Inicializa o commit e o gerador com sucesso padrão.
    /// </summary>
    public GenerateSiteReportPdfCommandTests()
    {
        _unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(1));
        _generator.GenerateAsync(Arg.Any<SiteReportPdfModel>(), Arg.Any<CancellationToken>())
            .Returns(Result<byte[]>.Success([0x25, 0x50, 0x44, 0x46]));
        _pdfStore.SaveAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(call => Result<string>.Success($"tenant/{call.ArgAt<Guid>(0):N}/{call.ArgAt<Guid>(1):N}.pdf"));
    }

    /// <summary>
    /// Put ocorre antes de gravar PdfObjectKey.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoPutOk_DeveGravarPdfObjectKeyDepoisDoPut()
    {
        var report = Seed();
        var handler = CreateHandler();

        var result = await handler.Handle(new GenerateSiteReportPdfCommand(report.Id, WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        report.PdfObjectKey.Should().NotBeNullOrWhiteSpace();
        await _pdfStore.Received(1).SaveAsync(WorkspaceId, report.Id, Arg.Any<Stream>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Falha de put devolve Storage.WriteFailed e o relatório JSON permanece sem chave.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoPutFalha_DeveRetornarWriteFailedSemChave()
    {
        var report = Seed();
        _pdfStore.SaveAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(Result<string>.Failure(StorageErrors.WriteFailed));
        var handler = CreateHandler();

        var result = await handler.Handle(new GenerateSiteReportPdfCommand(report.Id, WorkspaceId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(StorageErrors.WriteFailed.Code);
        report.PdfObjectKey.Should().BeNull();
        report.Findings.Should().NotBeEmpty();
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Relatório com chave já gravada é idempotente e não gera de novo.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoChaveJaExiste_DeveSerIdempotente()
    {
        var report = Seed();
        report.AssignPdfObjectKey("tenant/workspace/report.pdf").IsSuccess.Should().BeTrue();
        var handler = CreateHandler();

        var result = await handler.Handle(new GenerateSiteReportPdfCommand(report.Id, WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _generator.DidNotReceive().GenerateAsync(Arg.Any<SiteReportPdfModel>(), Arg.Any<CancellationToken>());
        await _pdfStore.DidNotReceive().SaveAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Relatório de outro workspace devolve Site.ReportNotFound.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceDivergente_DeveRetornarReportNotFound()
    {
        var report = Seed();
        var handler = CreateHandler();

        var result = await handler.Handle(new GenerateSiteReportPdfCommand(report.Id, OtherWorkspaceId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportNotFound.Code);
    }

    /// <summary>
    /// Commit falho depois do put apaga o objeto e não deixa chave no relatório em memória após falha.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoCommitFalha_DeveApagarObjeto()
    {
        var report = Seed();
        _unitOfWork.CommitAsync(Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new InvalidOperationException("sql"));
        _pdfStore.DeleteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        var handler = CreateHandler();

        var result = await handler.Handle(new GenerateSiteReportPdfCommand(report.Id, WorkspaceId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(StorageErrors.WriteFailed.Code);
        await _pdfStore.Received(1).DeleteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Descartar relatório com PDF apaga o objeto.
    /// </summary>
    [Fact]
    public async Task Discard_QuandoPdfExiste_DeveApagarObjeto()
    {
        var runId = Guid.NewGuid();
        var report = SiteReport.Create(WorkspaceId, SiteReportKind.Seo, runId, 1, true, [TitleMissing()]).Value;
        report.AssignPdfObjectKey("tenant/workspace/report.pdf").IsSuccess.Should().BeTrue();
        await _reports.AddAsync(report, CancellationToken.None);
        _pdfStore.DeleteAsync("tenant/workspace/report.pdf", Arg.Any<CancellationToken>()).Returns(Result.Success());
        var discard = new DiscardSiteReportCommandHandler(new SiteReportStore(_reports, _unitOfWork), _reports, _pdfStore);

        var result = await discard.Handle(new DiscardSiteReportCommand(runId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        report.Status.Should().Be(SiteReportStatus.Discarded);
        await _pdfStore.Received(1).DeleteAsync("tenant/workspace/report.pdf", Arg.Any<CancellationToken>());
    }

    private GenerateSiteReportPdfCommandHandler CreateHandler() =>
        new(_reports, _unitOfWork, _generator, _pdfStore);

    private SiteReport Seed()
    {
        var report = SiteReport.Create(WorkspaceId, SiteReportKind.Seo, Guid.NewGuid(), 1, true, [TitleMissing()]).Value;
        _reports.Items.Add(report);
        return report;
    }

    private static SiteFinding TitleMissing() =>
        SiteFinding.Create(
            SeoFindingCodes.TitleMissing,
            SiteFindingSeverity.High,
            "https://cliente.example/",
            "A home não declara a tag title.",
            "Incluir um title único com até 60 caracteres.").Value;
}
