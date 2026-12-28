using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using NSubstitute;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Application.Reports;
using SiteIntelligence.Application.Reports.Commands.DiscardSiteReport;
using SiteIntelligence.Application.Reports.Commands.RecordSiteReport;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application;

/// <summary>
/// Testes do comando que grava o relatório da corrida Seo/Geo (Subfase 1.3).
/// </summary>
public sealed class RecordSiteReportCommandTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid RunId = Guid.Parse("3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910");

    private readonly InMemorySiteReportRepository _reports = new();
    private readonly ISiteIntelligenceUnitOfWork _unitOfWork = Substitute.For<ISiteIntelligenceUnitOfWork>();

    /// <summary>
    /// Inicializa o commit em memória.
    /// </summary>
    public RecordSiteReportCommandTests()
    {
        _unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(1));
    }

    /// <summary>
    /// Workspace vazio devolve Site.WorkspaceRequired sem gravar.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceVazio_DeveRetornarWorkspaceRequired()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new RecordSiteReportCommand(Guid.Empty, SiteReportKind.Seo, RunId),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.WorkspaceRequired.Code);
        _reports.Items.Should().BeEmpty();
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Kind fora de Seo/Geo devolve Site.ReportInvalid.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoKindInvalido_DeveRetornarReportInvalid()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new RecordSiteReportCommand(WorkspaceId, (SiteReportKind)99, RunId),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
        _reports.Items.Should().BeEmpty();
    }

    /// <summary>
    /// RunId vazio devolve Site.ReportInvalid.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoRunIdVazio_DeveRetornarReportInvalid()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new RecordSiteReportCommand(WorkspaceId, SiteReportKind.Seo, Guid.Empty),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
        _reports.Items.Should().BeEmpty();
    }

    /// <summary>
    /// Sucesso grava relatório Seo sem crawl e devolve o identificador.
    /// </summary>
    [Theory]
    [InlineData(SiteReportKind.Seo)]
    [InlineData(SiteReportKind.Geo)]
    public async Task Handle_QuandoValido_DeveGravarRelatorioSemCrawl(SiteReportKind kind)
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new RecordSiteReportCommand(WorkspaceId, kind, RunId),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBe(Guid.Empty);
        _reports.Items.Should().ContainSingle();
        var stored = _reports.Items[0];
        stored.Id.Should().Be(result.Value);
        stored.WorkspaceId.Should().Be(WorkspaceId);
        stored.Kind.Should().Be(kind);
        stored.RunId.Should().Be(RunId);
        stored.Status.Should().Be(SiteReportStatus.Recorded);
        stored.CrawlRan.Should().BeFalse();
        stored.PagesCrawled.Should().Be(0);
        stored.Findings.Should().BeEmpty();
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Segunda chamada com o mesmo RunId devolve o mesmo reportId sem segunda linha.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoMesmoRunId_DeveSerIdempotente()
    {
        var handler = CreateHandler();
        var first = await handler.Handle(
            new RecordSiteReportCommand(WorkspaceId, SiteReportKind.Seo, RunId),
            CancellationToken.None);

        var second = await handler.Handle(
            new RecordSiteReportCommand(WorkspaceId, SiteReportKind.Seo, RunId),
            CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        second.Value.Should().Be(first.Value);
        _reports.Items.Should().ContainSingle();
    }

    private RecordSiteReportCommandHandler CreateHandler() =>
        new(new SiteReportStore(_reports, _unitOfWork));
}

/// <summary>
/// Testes do comando que descarta o relatório quando o gate recusa a proposta (Subfase 1.3).
/// </summary>
public sealed class DiscardSiteReportCommandTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid RunId = Guid.Parse("3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910");

    private readonly InMemorySiteReportRepository _reports = new();
    private readonly ISiteIntelligenceUnitOfWork _unitOfWork = Substitute.For<ISiteIntelligenceUnitOfWork>();

    /// <summary>
    /// Inicializa o commit em memória.
    /// </summary>
    public DiscardSiteReportCommandTests()
    {
        _unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(1));
    }

    /// <summary>
    /// Relatório Recorded passa a Discarded.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoRecorded_DeveDescartar()
    {
        var report = SiteReport.Create(WorkspaceId, SiteReportKind.Seo, RunId, 0, false, []).Value;
        await _reports.AddAsync(report, CancellationToken.None);
        var handler = CreateHandler();

        var result = await handler.Handle(new DiscardSiteReportCommand(RunId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        report.Status.Should().Be(SiteReportStatus.Discarded);
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Corrida sem relatório devolve Site.ReportNotFound.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoAusente_DeveRetornarReportNotFound()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(new DiscardSiteReportCommand(RunId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportNotFound.Code);
        result.Error.Type.Should().Be(ErrorType.NotFound);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    private DiscardSiteReportCommandHandler CreateHandler() =>
        new(
            new SiteReportStore(_reports, _unitOfWork),
            _reports,
            Substitute.For<BuildingBlocks.Application.Storage.IReportPdfStore>());
}

/// <summary>
/// Repositório em memória para os testes de comando da subfase 1.3.
/// </summary>
internal sealed class InMemorySiteReportRepository : ISiteReportRepository
{
    public List<SiteReport> Items { get; } = [];

    /// <inheritdoc />
    public Task<SiteReport?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Items.FirstOrDefault(report => report.Id == id));
    }

    /// <inheritdoc />
    public Task<SiteReport?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetByIdAsync(id, cancellationToken);

    /// <inheritdoc />
    public Task<SiteReport?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Items.FirstOrDefault(report => report.RunId == runId));
    }

    /// <inheritdoc />
    public Task<SiteReport?> GetByRunIdForUpdateAsync(Guid runId, CancellationToken cancellationToken = default) =>
        GetByRunIdAsync(runId, cancellationToken);

    /// <inheritdoc />
    public Task AddAsync(SiteReport report, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Items.Add(report);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task UpdateAsync(SiteReport report, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<SiteReport>> ListByWorkspaceAndKindAsync(
        Guid workspaceId,
        SiteReportKind kind,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<SiteReport> listed = Items
            .Where(report => report.WorkspaceId == workspaceId && report.Kind == kind)
            .ToList();
        return Task.FromResult(listed);
    }
}
