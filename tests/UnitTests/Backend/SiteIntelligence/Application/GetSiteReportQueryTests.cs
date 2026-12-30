using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Application.Reports.Queries.GetSiteReport;
using SiteIntelligence.Contracts.Reports;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application;

/// <summary>
/// Testes da consulta <see cref="GetSiteReportQuery"/> (Subfase 3.2).
/// </summary>
public sealed class GetSiteReportQueryTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid OtherWorkspaceId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    /// <summary>
    /// A consulta exige agents.read no workspace informado.
    /// </summary>
    [Fact]
    public void Query_DeveExigirPermissaoAgentsRead()
    {
        var attribute = typeof(GetSiteReportQuery)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Cast<RequireTenantPermissionAttribute>()
            .Single();

        attribute.Permission.Should().Be(TenantPermission.AgentsRead);
        attribute.WorkspaceIdProperty.Should().Be(nameof(GetSiteReportQuery.WorkspaceId));
    }

    /// <summary>
    /// Workspace vazio não consulta o repositório.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceVazio_DeveFalharSemRepositorio()
    {
        var reports = new TrackingSiteReportRepository();
        var handler = new GetSiteReportQueryHandler(reports);

        var result = await handler.Handle(new GetSiteReportQuery(Guid.NewGuid(), Guid.Empty), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.WorkspaceRequired.Code);
        reports.GetByIdCalls.Should().Be(0);
    }

    /// <summary>
    /// Relatório inexistente, de outro workspace ou descartado devolve Site.ReportNotFound.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoAusenteOuDescartado_DeveRetornarReportNotFound()
    {
        var discarded = Crawled(WorkspaceId, []);
        discarded.MarkDiscarded().IsSuccess.Should().BeTrue();
        var other = Crawled(OtherWorkspaceId, []);
        var reports = new InMemorySiteReportRepository();
        reports.Items.Add(discarded);
        reports.Items.Add(other);
        var handler = new GetSiteReportQueryHandler(reports);

        var missing = await handler.Handle(new GetSiteReportQuery(Guid.NewGuid(), WorkspaceId), CancellationToken.None);
        var mismatch = await handler.Handle(new GetSiteReportQuery(other.Id, WorkspaceId), CancellationToken.None);
        var discardedResult = await handler.Handle(new GetSiteReportQuery(discarded.Id, WorkspaceId), CancellationToken.None);

        missing.Error.Code.Should().Be(SiteIntelligenceErrors.ReportNotFound.Code);
        mismatch.Error.Code.Should().Be(SiteIntelligenceErrors.ReportNotFound.Code);
        discardedResult.Error.Code.Should().Be(SiteIntelligenceErrors.ReportNotFound.Code);
    }

    /// <summary>
    /// Relatório válido devolve achados, sumário e avisos.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoRelatorioValido_DeveDevolverAchadosSumarioEAvisos()
    {
        var finding = SiteFinding.Create(
            SeoFindingCodes.TitleMissing,
            SiteFindingSeverity.High,
            "https://cliente.example/",
            "A home não declara a tag title.",
            "Incluir um title único com até 60 caracteres.").Value;
        var report = Crawled(WorkspaceId, [finding]);
        report.ApplySynthesis(
            "A home perde indexação por title ausente.",
            [SiteReportAction.Create(SeoFindingCodes.TitleMissing, SiteReportActionLevel.Low, SiteReportActionLevel.High).Value],
            42).IsSuccess.Should().BeTrue();
        var reports = new InMemorySiteReportRepository();
        reports.Items.Add(report);
        var handler = new GetSiteReportQueryHandler(reports);

        var result = await handler.Handle(new GetSiteReportQuery(report.Id, WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(report.Id);
        result.Value.WorkspaceId.Should().Be(WorkspaceId);
        result.Value.Kind.Should().Be("Seo");
        result.Value.Summary.Should().Be("A home perde indexação por title ausente.");
        result.Value.Warnings.Should().BeEmpty();
        result.Value.Findings.Should().ContainSingle(item => item.Code == SeoFindingCodes.TitleMissing);
        result.Value.Actions.Should().ContainSingle(item => item.FindingCode == SeoFindingCodes.TitleMissing);
        result.Value.Should().BeOfType<SiteReportDto>();
    }

    /// <summary>
    /// Falha da síntese permanece no DTO como aviso, sem omitir os achados.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoSinteseIndisponivel_DeveDevolverAviso()
    {
        var finding = SiteFinding.Create(
            SeoFindingCodes.TitleMissing,
            SiteFindingSeverity.High,
            "https://cliente.example/",
            "A home não declara a tag title.",
            "Incluir um title único com até 60 caracteres.").Value;
        var report = Crawled(WorkspaceId, [finding]);
        report.MarkSummaryUnavailable().IsSuccess.Should().BeTrue();
        var reports = new InMemorySiteReportRepository();
        reports.Items.Add(report);
        var handler = new GetSiteReportQueryHandler(reports);

        var result = await handler.Handle(new GetSiteReportQuery(report.Id, WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Summary.Should().BeNull();
        result.Value.Warnings.Should().Contain("Site.SummaryUnavailable");
        result.Value.Findings.Should().ContainSingle();
    }

    private static SiteReport Crawled(Guid workspaceId, IReadOnlyList<SiteFinding> findings) =>
        SiteReport.Create(workspaceId, SiteReportKind.Seo, Guid.NewGuid(), 1, true, findings).Value;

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
