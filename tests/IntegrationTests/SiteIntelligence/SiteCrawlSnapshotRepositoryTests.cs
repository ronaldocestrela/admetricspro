using FluentAssertions;
using IntegrationTests.Infrastructure;
using SiteIntelligence.Domain.Reports;
using SiteIntelligence.Infrastructure.Persistence;
using SiteIntelligence.Infrastructure.Persistence.Repositories;

namespace IntegrationTests.SiteIntelligence;

/// <summary>
/// Testes de integração dos metadados de snapshot no schema siteintel (Subfase 4.2).
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class SiteCrawlSnapshotRepositoryTests(SqlServerFixture fixture)
{
    /// <summary>
    /// Persiste metadados, relê o mais recente do workspace e isola outro tenant.
    /// </summary>
    [Fact]
    public async Task SnapshotRepository_Should_Add_And_GetLatestByWorkspace()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateMigratedDatabaseAsync(tenantId);
        await using var scope = OpenScope(connectionString, tenantId);

        var workspaceId = Guid.NewGuid();
        var older = SiteCrawlSnapshotRecord.Create(
            workspaceId,
            "https://cliente.example/",
            new DateTime(2026, 12, 27, 10, 0, 0, DateTimeKind.Utc),
            1,
            $"{tenantId:N}/{workspaceId:N}/crawl/{Guid.NewGuid():N}.json",
            SiteReportKind.Seo,
            Guid.NewGuid()).Value;
        var newer = SiteCrawlSnapshotRecord.Create(
            workspaceId,
            "https://cliente.example/",
            new DateTime(2026, 12, 28, 10, 0, 0, DateTimeKind.Utc),
            2,
            $"{tenantId:N}/{workspaceId:N}/crawl/{Guid.NewGuid():N}.json",
            SiteReportKind.Geo,
            Guid.NewGuid()).Value;
        var otherWorkspace = SiteCrawlSnapshotRecord.Create(
            Guid.NewGuid(),
            "https://outro.example/",
            new DateTime(2026, 12, 28, 11, 0, 0, DateTimeKind.Utc),
            1,
            $"{tenantId:N}/{Guid.NewGuid():N}/crawl/{Guid.NewGuid():N}.json",
            SiteReportKind.Seo,
            Guid.NewGuid()).Value;

        await scope.Snapshots.AddAsync(older, CancellationToken.None);
        await scope.Snapshots.AddAsync(newer, CancellationToken.None);
        await scope.Snapshots.AddAsync(otherWorkspace, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        var latest = await scope.Snapshots.GetLatestByWorkspaceAsync(workspaceId, CancellationToken.None);
        latest.Should().NotBeNull();
        latest!.Id.Should().Be(newer.Id);
        latest.PagesCrawled.Should().Be(2);
        latest.SourceKind.Should().Be(SiteReportKind.Geo);
        latest.ObjectKey.Should().Be(newer.ObjectKey);

        (await scope.Snapshots.GetLatestByWorkspaceAsync(Guid.NewGuid(), CancellationToken.None))
            .Should().BeNull();

        var otherTenantId = Guid.NewGuid();
        var otherConnection = await CreateMigratedDatabaseAsync(otherTenantId);
        await using var otherScope = OpenScope(otherConnection, otherTenantId);
        (await otherScope.Snapshots.GetLatestByWorkspaceAsync(workspaceId, CancellationToken.None))
            .Should().BeNull();
    }

    /// <summary>
    /// Token já cancelado interrompe o repositório antes de abrir o contexto.
    /// </summary>
    [Fact]
    public async Task SnapshotRepository_Should_Throw_WhenCancellationTokenAlreadyCanceled()
    {
        var resolver = new BlockingTenantConnectionResolver();
        var factory = new SiteIntelligenceDbContextFactory(resolver);
        var accessor = new SiteIntelligenceDbContextAccessor(factory);
        var snapshots = new SiteCrawlSnapshotRepository(accessor);
        var canceled = new CancellationToken(canceled: true);
        var record = SiteCrawlSnapshotRecord.Create(
            Guid.NewGuid(),
            "https://cliente.example/",
            DateTime.UtcNow,
            1,
            "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb/crawl/cccccccccccccccccccccccccccccccc.json",
            SiteReportKind.Seo,
            Guid.NewGuid()).Value;

        var add = async () => await snapshots.AddAsync(record, canceled);
        await add.Should().ThrowAsync<OperationCanceledException>();
        var latest = async () => await snapshots.GetLatestByWorkspaceAsync(record.WorkspaceId, canceled);
        await latest.Should().ThrowAsync<OperationCanceledException>();
        resolver.WasCalled.Should().BeFalse();
    }

    private async Task<string> CreateMigratedDatabaseAsync(Guid tenantId)
    {
        var databaseName = $"Tenant_SiteIntelSnap_{Guid.NewGuid():N}";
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
            new SiteCrawlSnapshotRepository(accessor),
            new SiteIntelligenceUnitOfWork(accessor),
            accessor);
    }

    private sealed class PersistenceScope(
        SiteCrawlSnapshotRepository snapshots,
        SiteIntelligenceUnitOfWork unitOfWork,
        SiteIntelligenceDbContextAccessor accessor) : IAsyncDisposable
    {
        public SiteCrawlSnapshotRepository Snapshots { get; } = snapshots;

        public SiteIntelligenceUnitOfWork UnitOfWork { get; } = unitOfWork;

        public ValueTask DisposeAsync() => accessor.DisposeAsync();
    }

    private sealed class BlockingTenantConnectionResolver : BuildingBlocks.Application.MultiTenancy.ITenantConnectionResolver
    {
        public bool WasCalled { get; private set; }

        public Task<BuildingBlocks.Domain.Primitives.Result<string>> ResolveConnectionStringAsync(
            Guid tenantId,
            CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            throw new InvalidOperationException("O contexto não deve ser aberto com token já cancelado.");
        }

        public Task<BuildingBlocks.Domain.Primitives.Result<string>> ResolveConnectionStringBySubdomainAsync(
            string subdomain,
            CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            throw new InvalidOperationException("O contexto não deve ser aberto com token já cancelado.");
        }

        public Task<BuildingBlocks.Domain.Primitives.Result<string>> ResolveCurrentTenantConnectionStringAsync(
            CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            throw new InvalidOperationException("O contexto não deve ser aberto com token já cancelado.");
        }

        public void InvalidateCache(Guid tenantId) => WasCalled = true;

        public void InvalidateCacheBySubdomain(string subdomain) => WasCalled = true;
    }
}
