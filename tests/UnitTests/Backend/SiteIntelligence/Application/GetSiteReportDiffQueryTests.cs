using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Application.Reports.Queries.GetSiteReportDiff;
using SiteIntelligence.Contracts.Reports;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application;

/// <summary>
/// Testes da consulta <see cref="GetSiteReportDiffQuery"/> (Subfase 7.1).
/// </summary>
public sealed class GetSiteReportDiffQueryTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid OtherWorkspaceId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    /// <summary>
    /// A consulta exige agents.read no workspace informado.
    /// </summary>
    [Fact]
    public void Query_DeveExigirPermissaoAgentsRead()
    {
        var attribute = typeof(GetSiteReportDiffQuery)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Cast<RequireTenantPermissionAttribute>()
            .Single();

        attribute.Permission.Should().Be(TenantPermission.AgentsRead);
        attribute.WorkspaceIdProperty.Should().Be(nameof(GetSiteReportDiffQuery.WorkspaceId));
    }

    /// <summary>
    /// Workspace vazio não consulta o repositório.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceVazio_DeveFalharSemRepositorio()
    {
        var reports = new TrackingSiteReportRepository();
        var handler = new GetSiteReportDiffQueryHandler(reports);

        var result = await handler.Handle(
            new GetSiteReportDiffQuery(Guid.NewGuid(), Guid.NewGuid(), Guid.Empty),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.WorkspaceRequired.Code);
        reports.GetByIdCalls.Should().Be(0);
    }

    /// <summary>
    /// Identificador vazio ou against vazio falham sem revelar o relatório.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoIdVazio_DeveFalhar()
    {
        var reports = new TrackingSiteReportRepository();
        var handler = new GetSiteReportDiffQueryHandler(reports);

        var missingId = await handler.Handle(
            new GetSiteReportDiffQuery(Guid.Empty, Guid.NewGuid(), WorkspaceId),
            CancellationToken.None);
        var missingAgainst = await handler.Handle(
            new GetSiteReportDiffQuery(Guid.NewGuid(), Guid.Empty, WorkspaceId),
            CancellationToken.None);

        missingId.Error.Code.Should().Be(SiteIntelligenceErrors.ReportNotFound.Code);
        missingAgainst.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
        reports.GetByIdCalls.Should().Be(0);
    }

    /// <summary>
    /// Relatório inexistente, de outro workspace ou descartado devolve Site.ReportNotFound.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoAusenteOuDescartado_DeveRetornarReportNotFound()
    {
        var current = Crawled(WorkspaceId, SiteReportKind.Seo, []);
        var discarded = Crawled(WorkspaceId, SiteReportKind.Seo, []);
        discarded.MarkDiscarded().IsSuccess.Should().BeTrue();
        var other = Crawled(OtherWorkspaceId, SiteReportKind.Seo, []);
        var reports = new InMemorySiteReportRepository();
        reports.Items.Add(current);
        reports.Items.Add(discarded);
        reports.Items.Add(other);
        var handler = new GetSiteReportDiffQueryHandler(reports);

        var missing = await handler.Handle(
            new GetSiteReportDiffQuery(Guid.NewGuid(), current.Id, WorkspaceId),
            CancellationToken.None);
        var mismatch = await handler.Handle(
            new GetSiteReportDiffQuery(other.Id, current.Id, WorkspaceId),
            CancellationToken.None);
        var discardedResult = await handler.Handle(
            new GetSiteReportDiffQuery(discarded.Id, current.Id, WorkspaceId),
            CancellationToken.None);
        var againstMissing = await handler.Handle(
            new GetSiteReportDiffQuery(current.Id, Guid.NewGuid(), WorkspaceId),
            CancellationToken.None);

        missing.Error.Code.Should().Be(SiteIntelligenceErrors.ReportNotFound.Code);
        mismatch.Error.Code.Should().Be(SiteIntelligenceErrors.ReportNotFound.Code);
        discardedResult.Error.Code.Should().Be(SiteIntelligenceErrors.ReportNotFound.Code);
        againstMissing.Error.Code.Should().Be(SiteIntelligenceErrors.ReportNotFound.Code);
    }

    /// <summary>
    /// Kinds diferentes devolvem Site.ReportInvalid.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoKindsDiferentes_DeveRetornarReportInvalid()
    {
        var seo = Crawled(WorkspaceId, SiteReportKind.Seo, []);
        var geo = Crawled(WorkspaceId, SiteReportKind.Geo, []);
        var reports = new InMemorySiteReportRepository();
        reports.Items.Add(seo);
        reports.Items.Add(geo);
        var handler = new GetSiteReportDiffQueryHandler(reports);

        var result = await handler.Handle(
            new GetSiteReportDiffQuery(seo.Id, geo.Id, WorkspaceId),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
    }

    /// <summary>
    /// Diff válido devolve entered, exited e severityChanged sem HTML.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoRelatoriosValidos_DeveDevolverDiff()
    {
        var exited = Finding("Seo.TitleMissing", SiteFindingSeverity.High);
        var entered = Finding("Seo.MetaDescriptionMissing", SiteFindingSeverity.Medium);
        var previous = Finding("Seo.H1Missing", SiteFindingSeverity.Low);
        var currentFinding = Finding("Seo.H1Missing", SiteFindingSeverity.High);
        var against = Crawled(WorkspaceId, SiteReportKind.Seo, [exited, previous]);
        var current = Crawled(WorkspaceId, SiteReportKind.Seo, [entered, currentFinding]);
        var reports = new InMemorySiteReportRepository();
        reports.Items.Add(against);
        reports.Items.Add(current);
        var handler = new GetSiteReportDiffQueryHandler(reports);

        var result = await handler.Handle(
            new GetSiteReportDiffQuery(current.Id, against.Id, WorkspaceId),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeOfType<SiteReportDiffDto>();
        result.Value.ReportId.Should().Be(current.Id);
        result.Value.AgainstReportId.Should().Be(against.Id);
        result.Value.WorkspaceId.Should().Be(WorkspaceId);
        result.Value.Kind.Should().Be("Seo");
        result.Value.Entered.Should().ContainSingle(item => item.Code == "Seo.MetaDescriptionMissing");
        result.Value.Exited.Should().ContainSingle(item => item.Code == "Seo.TitleMissing");
        result.Value.SeverityChanged.Should().ContainSingle(item =>
            item.Code == "Seo.H1Missing" && item.PreviousSeverity == "Low" && item.CurrentSeverity == "High");
    }

    /// <summary>
    /// Comparar o relatório consigo mesmo devolve as três listas vazias.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoAgainstIgualAoId_DeveDevolverListasVazias()
    {
        var report = Crawled(WorkspaceId, SiteReportKind.Seo, [Finding("Seo.TitleMissing", SiteFindingSeverity.High)]);
        var reports = new InMemorySiteReportRepository();
        reports.Items.Add(report);
        var handler = new GetSiteReportDiffQueryHandler(reports);

        var result = await handler.Handle(
            new GetSiteReportDiffQuery(report.Id, report.Id, WorkspaceId),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Entered.Should().BeEmpty();
        result.Value.Exited.Should().BeEmpty();
        result.Value.SeverityChanged.Should().BeEmpty();
    }

    private static SiteReport Crawled(Guid workspaceId, SiteReportKind kind, IReadOnlyList<SiteFinding> findings) =>
        SiteReport.Create(workspaceId, kind, Guid.NewGuid(), 1, true, findings).Value;

    private static SiteFinding Finding(string code, SiteFindingSeverity severity) =>
        SiteFinding.Create(
            code,
            severity,
            "https://cliente.example/",
            "Evidência do achado.",
            "Corrigir o achado.").Value;

    private sealed class TrackingSiteReportRepository : ISiteReportRepository
    {
        private readonly InMemorySiteReportRepository _inner = new();

        public int GetByIdCalls { get; private set; }

        public Task<SiteReport?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            GetByIdCalls++;
            return _inner.GetByIdAsync(id, cancellationToken);
        }

        public Task<SiteReport?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
            _inner.GetByIdForUpdateAsync(id, cancellationToken);

        public Task<SiteReport?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default) =>
            _inner.GetByRunIdAsync(runId, cancellationToken);

        public Task<SiteReport?> GetByRunIdForUpdateAsync(Guid runId, CancellationToken cancellationToken = default) =>
            _inner.GetByRunIdForUpdateAsync(runId, cancellationToken);

        public Task AddAsync(SiteReport report, CancellationToken cancellationToken = default) =>
            _inner.AddAsync(report, cancellationToken);

        public Task UpdateAsync(SiteReport report, CancellationToken cancellationToken = default) =>
            _inner.UpdateAsync(report, cancellationToken);

        public Task<IReadOnlyList<SiteReport>> ListByWorkspaceAndKindAsync(
            Guid workspaceId,
            SiteReportKind kind,
            CancellationToken cancellationToken = default) =>
            _inner.ListByWorkspaceAndKindAsync(workspaceId, kind, cancellationToken);
    }
}
