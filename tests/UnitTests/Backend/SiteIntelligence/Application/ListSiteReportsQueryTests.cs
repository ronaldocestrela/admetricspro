using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Application.Reports.Queries.ListSiteReports;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application;

/// <summary>
/// Testes da consulta <see cref="ListSiteReportsQuery"/> (Subfase 3.2).
/// </summary>
public sealed class ListSiteReportsQueryTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid OtherWorkspaceId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    /// <summary>
    /// A consulta exige agents.read no workspace informado.
    /// </summary>
    [Fact]
    public void Query_DeveExigirPermissaoAgentsRead()
    {
        var attribute = typeof(ListSiteReportsQuery)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Cast<RequireTenantPermissionAttribute>()
            .Single();

        attribute.Permission.Should().Be(TenantPermission.AgentsRead);
        attribute.WorkspaceIdProperty.Should().Be(nameof(ListSiteReportsQuery.WorkspaceId));
    }

    /// <summary>
    /// Workspace vazio não consulta o repositório.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceVazio_DeveFalharSemRepositorio()
    {
        var reports = new TrackingSiteReportRepository();
        var handler = new ListSiteReportsQueryHandler(reports);

        var result = await handler.Handle(new ListSiteReportsQuery(Guid.Empty, "Seo"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.WorkspaceRequired.Code);
        reports.ListCalls.Should().Be(0);
    }

    /// <summary>
    /// Kind ausente ou desconhecido devolve Site.ReportInvalid.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("seo")]
    [InlineData("PaidMeta")]
    public async Task Handle_QuandoKindInvalido_DeveRetornarReportInvalid(string? kind)
    {
        var reports = new TrackingSiteReportRepository();
        var handler = new ListSiteReportsQueryHandler(reports);

        var result = await handler.Handle(new ListSiteReportsQuery(WorkspaceId, kind!), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
        reports.ListCalls.Should().Be(0);
    }

    /// <summary>
    /// Lista omite descartados e outro workspace, e devolve o mais recente primeiro.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoHaRelatorios_DeveOrdenarMaisRecenteEOmitirDescartado()
    {
        var older = SiteReport.Create(WorkspaceId, SiteReportKind.Seo, Guid.NewGuid(), 1, true, []).Value;
        await Task.Delay(5);
        var newer = SiteReport.Create(WorkspaceId, SiteReportKind.Seo, Guid.NewGuid(), 1, true, []).Value;
        var discarded = SiteReport.Create(WorkspaceId, SiteReportKind.Seo, Guid.NewGuid(), 1, true, []).Value;
        discarded.MarkDiscarded().IsSuccess.Should().BeTrue();
        var geo = SiteReport.Create(WorkspaceId, SiteReportKind.Geo, Guid.NewGuid(), 1, true, []).Value;
        var other = SiteReport.Create(OtherWorkspaceId, SiteReportKind.Seo, Guid.NewGuid(), 1, true, []).Value;
        var reports = new InMemorySiteReportRepository();
        reports.Items.AddRange([older, newer, discarded, geo, other]);
        var handler = new ListSiteReportsQueryHandler(reports);

        var result = await handler.Handle(new ListSiteReportsQuery(WorkspaceId, "Seo"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Select(item => item.Id).Should().Equal(newer.Id, older.Id);
        result.Value.Should().OnlyContain(item => item.Kind == "Seo" && item.WorkspaceId == WorkspaceId);
    }

    private sealed class TrackingSiteReportRepository : ISiteReportRepository
    {
        private readonly InMemorySiteReportRepository _inner = new();

        public int ListCalls { get; private set; }

        public Task<SiteReport?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            _inner.GetByIdAsync(id, cancellationToken);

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
            CancellationToken cancellationToken = default)
        {
            ListCalls++;
            return _inner.ListByWorkspaceAndKindAsync(workspaceId, kind, cancellationToken);
        }
    }
}
