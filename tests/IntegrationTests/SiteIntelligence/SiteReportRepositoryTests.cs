using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using IntegrationTests.Infrastructure;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Domain.Reports;
using SiteIntelligence.Infrastructure.Persistence;
using SiteIntelligence.Infrastructure.Persistence.Repositories;

namespace IntegrationTests.SiteIntelligence;

/// <summary>
/// Testes de integração do repositório de relatórios e do commit.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class SiteReportRepositoryTests(SqlServerFixture fixture)
{
    /// <summary>
    /// Persiste um relatório com achados, relê pelo identificador e lista por workspace e kind.
    /// </summary>
    [Fact]
    public async Task ReportRepository_Should_Add_Read_And_ListByWorkspaceAndKind()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateMigratedDatabaseAsync(tenantId);
        await using var scope = OpenScope(connectionString, tenantId);

        var missing = await scope.Reports.GetByIdAsync(Guid.NewGuid(), CancellationToken.None);
        missing.Should().BeNull();

        var workspaceId = Guid.NewGuid();
        var finding = SiteFinding.Create(
            "Seo.H1Missing",
            SiteFindingSeverity.Medium,
            "https://cliente.example/oferta",
            "A página de oferta não tem h1.",
            "Incluir um único h1 descrevendo a oferta.").Value;
        var runId = Guid.NewGuid();
        var report = SiteReport.Create(
            workspaceId,
            SiteReportKind.Seo,
            runId,
            pagesCrawled: 4,
            crawlRan: true,
            findings: [finding]).Value;
        var otherKind = SiteReport.Create(
            workspaceId,
            SiteReportKind.Geo,
            pagesCrawled: 1,
            crawlRan: true,
            findings: []).Value;
        var otherWorkspace = SiteReport.Create(
            Guid.NewGuid(),
            SiteReportKind.Seo,
            pagesCrawled: 1,
            crawlRan: true,
            findings: []).Value;

        await scope.Reports.AddAsync(report, CancellationToken.None);
        await scope.Reports.AddAsync(otherKind, CancellationToken.None);
        await scope.Reports.AddAsync(otherWorkspace, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        var stored = await scope.Reports.GetByIdAsync(report.Id, CancellationToken.None);
        stored.Should().NotBeNull();
        stored!.WorkspaceId.Should().Be(workspaceId);
        stored.Kind.Should().Be(SiteReportKind.Seo);
        stored.PagesCrawled.Should().Be(4);
        stored.Findings.Should().ContainSingle(item => item.Code == "Seo.H1Missing");
        stored.RunId.Should().Be(runId);
        stored.Status.Should().Be(SiteReportStatus.Recorded);
        stored.SpeedStatus.Should().Be(SiteSpeedStatus.NotMeasured);
        stored.SpeedReason.Should().Be(SiteSpeedNotMeasuredReason.MissingApiKey);
        stored.LcpMilliseconds.Should().BeNull();

        var byRun = await scope.Reports.GetByRunIdAsync(runId, CancellationToken.None);
        byRun.Should().NotBeNull();
        byRun!.Id.Should().Be(report.Id);

        var listed = await scope.Reports.ListByWorkspaceAndKindAsync(
            workspaceId,
            SiteReportKind.Seo,
            CancellationToken.None);
        listed.Should().ContainSingle(item => item.Id == report.Id);
        listed.Should().NotContain(item => item.Id == otherKind.Id);
        listed.Should().NotContain(item => item.Id == otherWorkspace.Id);

        var tracked = await scope.Reports.GetByRunIdForUpdateAsync(runId, CancellationToken.None);
        tracked.Should().NotBeNull();
        tracked!.MarkDiscarded().IsSuccess.Should().BeTrue();
        await scope.Reports.UpdateAsync(tracked, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        var discarded = await scope.Reports.GetByIdAsync(report.Id, CancellationToken.None);
        discarded!.Status.Should().Be(SiteReportStatus.Discarded);

        (await scope.Reports.ListByWorkspaceAndKindAsync(
            workspaceId,
            SiteReportKind.Seo,
            CancellationToken.None)).Should().BeEmpty();

        (await scope.Reports.ListByWorkspaceAndKindAsync(
            Guid.NewGuid(),
            SiteReportKind.Seo,
            CancellationToken.None)).Should().BeEmpty();
    }

    /// <summary>
    /// Relê a seção de velocidade medida persistida no relatório SEO.
    /// </summary>
    [Fact]
    public async Task ReportRepository_Should_RoundTrip_MeasuredSpeed()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateMigratedDatabaseAsync(tenantId);
        await using var scope = OpenScope(connectionString, tenantId);

        var report = SiteReport.Create(
            Guid.NewGuid(),
            SiteReportKind.Seo,
            Guid.NewGuid(),
            pagesCrawled: 1,
            crawlRan: true,
            findings: [],
            SiteSpeedStatus.Measured,
            SiteSpeedNotMeasuredReason.None,
            lcpMilliseconds: 2100,
            inpMilliseconds: 180,
            cls: 0.05).Value;

        await scope.Reports.AddAsync(report, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        var stored = await scope.Reports.GetByIdAsync(report.Id, CancellationToken.None);
        stored.Should().NotBeNull();
        stored!.SpeedStatus.Should().Be(SiteSpeedStatus.Measured);
        stored.SpeedReason.Should().Be(SiteSpeedNotMeasuredReason.None);
        stored.LcpMilliseconds.Should().Be(2100);
        stored.InpMilliseconds.Should().Be(180);
        stored.Cls.Should().Be(0.05);
    }

    /// <summary>
    /// Relê sumário, ações, aviso e tokens da síntese persistidos no relatório SEO.
    /// </summary>
    [Fact]
    public async Task ReportRepository_Should_RoundTrip_Synthesis()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateMigratedDatabaseAsync(tenantId);
        await using var scope = OpenScope(connectionString, tenantId);

        var finding = SiteFinding.Create(
            "Seo.TitleMissing",
            SiteFindingSeverity.High,
            "https://cliente.example/",
            "A home não declara a tag title.",
            "Incluir um title único com até 60 caracteres.").Value;
        var report = SiteReport.Create(
            Guid.NewGuid(),
            SiteReportKind.Seo,
            Guid.NewGuid(),
            pagesCrawled: 1,
            crawlRan: true,
            findings: [finding]).Value;
        var action = SiteReportAction.Create(
            "Seo.TitleMissing",
            SiteReportActionLevel.Low,
            SiteReportActionLevel.High).Value;
        report.ApplySynthesis("A home perde indexação por title ausente.", [action], 144)
            .IsSuccess.Should().BeTrue();

        await scope.Reports.AddAsync(report, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        var stored = await scope.Reports.GetByIdAsync(report.Id, CancellationToken.None);
        stored.Should().NotBeNull();
        stored!.Summary.Should().Be("A home perde indexação por title ausente.");
        stored.Actions.Should().ContainSingle(item => item.FindingCode == "Seo.TitleMissing");
        stored.Actions[0].Effort.Should().Be(SiteReportActionLevel.Low);
        stored.Actions[0].Impact.Should().Be(SiteReportActionLevel.High);
        stored.Warnings.Should().BeEmpty();
        stored.SynthesisLanguageTokens.Should().Be(144);
        stored.Findings.Should().ContainSingle();
    }

    /// <summary>
    /// Token já cancelado interrompe o repositório e o commit antes de abrir o contexto.
    /// </summary>
    [Fact]
    public async Task Repositories_Should_Throw_WhenCancellationTokenAlreadyCanceled()
    {
        var resolver = new BlockingTenantConnectionResolver();
        var factory = new SiteIntelligenceDbContextFactory(resolver);
        var accessor = new SiteIntelligenceDbContextAccessor(factory);
        var reports = new SiteReportRepository(accessor);
        var unitOfWork = new SiteIntelligenceUnitOfWork(accessor);
        var canceled = new CancellationToken(canceled: true);

        var report = SiteReport.Create(
            Guid.NewGuid(),
            SiteReportKind.Geo,
            pagesCrawled: 1,
            crawlRan: true,
            findings: []).Value;

        await AssertCanceledAsync(() => reports.GetByIdAsync(report.Id, canceled));
        await AssertCanceledAsync(() => reports.GetByRunIdAsync(Guid.NewGuid(), canceled));
        await AssertCanceledAsync(() => reports.GetByRunIdForUpdateAsync(Guid.NewGuid(), canceled));
        await AssertCanceledAsync(() => reports.AddAsync(report, canceled));
        await AssertCanceledAsync(() => reports.UpdateAsync(report, canceled));
        await AssertCanceledAsync(() => reports.ListByWorkspaceAndKindAsync(
            report.WorkspaceId,
            report.Kind,
            canceled));
        await AssertCanceledAsync(() => unitOfWork.CommitAsync(canceled));

        resolver.WasCalled.Should().BeFalse();
    }

    private async Task<string> CreateMigratedDatabaseAsync(Guid tenantId)
    {
        var databaseName = $"Tenant_SiteIntelRepo_{Guid.NewGuid():N}";
        var connectionString = SiteIntelligenceTestDatabase.WithDatabase(fixture.ConnectionString, databaseName);
        await SiteIntelligenceTestDatabase.EnsureDatabaseCreatedAsync(connectionString);
        var migrator = new SiteIntelligenceSchemaMigrator(new FakeTenantConnectionResolver(new Dictionary<Guid, string>
        {
            [tenantId] = connectionString,
        }));
        var applied = await migrator.ApplyAsync(connectionString, CancellationToken.None);
        applied.IsSuccess.Should().BeTrue(applied.Error.Description);
        return connectionString;
    }

    private static PersistenceScope OpenScope(string connectionString, Guid tenantId)
    {
        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string>
        {
            [tenantId] = connectionString,
        });
        resolver.SetCurrentTenant(tenantId);
        var factory = new SiteIntelligenceDbContextFactory(resolver);
        var accessor = new SiteIntelligenceDbContextAccessor(factory);
        return new PersistenceScope(
            new SiteReportRepository(accessor),
            new SiteIntelligenceUnitOfWork(accessor),
            accessor);
    }

    private static async Task AssertCanceledAsync(Func<Task> action)
    {
        var thrown = await action.Should().ThrowAsync<OperationCanceledException>();
        thrown.Which.Should().BeOfType<OperationCanceledException>();
    }

    private sealed class PersistenceScope(
        ISiteReportRepository reports,
        ISiteIntelligenceUnitOfWork unitOfWork,
        SiteIntelligenceDbContextAccessor accessor) : IAsyncDisposable
    {
        public ISiteReportRepository Reports { get; } = reports;

        public ISiteIntelligenceUnitOfWork UnitOfWork { get; } = unitOfWork;

        public ValueTask DisposeAsync() => accessor.DisposeAsync();
    }

    /// <summary>
    /// Resolvedor que falha se o contexto for aberto. O teste de cancelamento não pode chegar aqui.
    /// </summary>
    private sealed class BlockingTenantConnectionResolver : ITenantConnectionResolver
    {
        public bool WasCalled { get; private set; }

        public Task<Result<string>> ResolveConnectionStringAsync(Guid tenantId, CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            throw new InvalidOperationException("O contexto não deve ser aberto com token já cancelado.");
        }

        public Task<Result<string>> ResolveConnectionStringBySubdomainAsync(string subdomain, CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            throw new InvalidOperationException("O contexto não deve ser aberto com token já cancelado.");
        }

        public Task<Result<string>> ResolveCurrentTenantConnectionStringAsync(CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            throw new InvalidOperationException("O contexto não deve ser aberto com token já cancelado.");
        }

        public void InvalidateCache(Guid tenantId) => WasCalled = true;

        public void InvalidateCacheBySubdomain(string subdomain) => WasCalled = true;
    }
}
