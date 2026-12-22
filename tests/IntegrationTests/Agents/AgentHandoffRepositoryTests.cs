using Agents.Application.Abstractions;
using Agents.Domain.Handoffs;
using Agents.Domain.Runs;
using Agents.Infrastructure.Persistence;
using Agents.Infrastructure.Persistence.Repositories;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IntegrationTests.Agents;

/// <summary>
/// Testes de integração do repositório de handoff, do schema e do índice vigente.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class AgentHandoffRepositoryTests(SqlServerFixture fixture)
{
    /// <summary>
    /// A migração cria agents.AgentHandoffs no histórico isolado e o round-trip relê o agregado.
    /// </summary>
    [Fact]
    public async Task HandoffRepository_Should_PersistRoundTrip_AndUseAgentsSchema()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateMigratedDatabaseAsync(tenantId);
        await using var scope = OpenScope(connectionString, tenantId);

        (await ReadTableNamesAsync(connectionString, "agents")).Should().Contain("AgentHandoffs");
        (await ReadMigrationIdsAsync(connectionString, "agents"))
            .Should().Contain(id => id.EndsWith("AddAgentHandoffs", StringComparison.Ordinal));

        var missing = await scope.Handoffs.GetByIdAsync(Guid.NewGuid(), CancellationToken.None);
        missing.Should().BeNull();

        var workspaceId = Guid.NewGuid();
        var createdAtUtc = new DateTime(2026, 12, 21, 21, 0, 0, DateTimeKind.Utc);
        var opened = AgentHandoff.Open(
            workspaceId,
            Guid.NewGuid(),
            AgentKind.Strategist,
            AgentKind.SocialIdeation,
            createdAtUtc);
        opened.IsSuccess.Should().BeTrue();
        var handoff = opened.Value;

        await scope.Handoffs.AddAsync(handoff, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        var stored = await scope.Handoffs.GetByIdAsync(handoff.Id, CancellationToken.None);
        stored.Should().NotBeNull();
        stored!.WorkspaceId.Should().Be(workspaceId);
        stored.SourceProposalId.Should().Be(handoff.SourceProposalId);
        stored.SourceKind.Should().Be(AgentKind.Strategist);
        stored.DestinationKind.Should().Be(AgentKind.SocialIdeation);
        stored.Status.Should().Be(HandoffStatus.Current);
        stored.CreatedAtUtc.Should().Be(createdAtUtc);
        stored.CreatedAtUtc.Kind.Should().Be(DateTimeKind.Utc);

        var current = await scope.Handoffs.GetCurrentByWorkspaceAndDestinationAsync(
            workspaceId,
            AgentKind.SocialIdeation,
            CancellationToken.None);
        current.Should().NotBeNull();
        current!.Id.Should().Be(handoff.Id);

        stored.MarkStale().IsSuccess.Should().BeTrue();
        await scope.Handoffs.UpdateAsync(stored, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        (await scope.Handoffs.GetCurrentByWorkspaceAndDestinationAsync(
            workspaceId,
            AgentKind.SocialIdeation,
            CancellationToken.None)).Should().BeNull();
        (await scope.Handoffs.ListCurrentByWorkspaceAsync(workspaceId, CancellationToken.None))
            .Should().BeEmpty();
        (await scope.Handoffs.GetByIdAsync(handoff.Id, CancellationToken.None))!
            .Status.Should().Be(HandoffStatus.Stale);
    }

    /// <summary>
    /// Lista Current e Stale do workspace e ignora outro workspace do mesmo tenant.
    /// </summary>
    [Fact]
    public async Task HandoffRepository_Should_ListCurrentAndStaleByWorkspace()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateMigratedDatabaseAsync(tenantId);
        await using var scope = OpenScope(connectionString, tenantId);

        var workspaceId = Guid.NewGuid();
        var otherWorkspaceId = Guid.NewGuid();
        var current = AgentHandoff.Open(
            workspaceId,
            Guid.NewGuid(),
            AgentKind.Strategist,
            AgentKind.SocialIdeation,
            new DateTime(2026, 12, 21, 21, 0, 0, DateTimeKind.Utc)).Value;
        var stale = AgentHandoff.Open(
            workspaceId,
            Guid.NewGuid(),
            AgentKind.Strategist,
            AgentKind.PaidMeta,
            new DateTime(2026, 12, 20, 18, 0, 0, DateTimeKind.Utc)).Value;
        stale.MarkStale().IsSuccess.Should().BeTrue();
        var other = AgentHandoff.Open(
            otherWorkspaceId,
            Guid.NewGuid(),
            AgentKind.Strategist,
            AgentKind.PaidGoogle,
            DateTime.UtcNow).Value;

        await scope.Handoffs.AddAsync(current, CancellationToken.None);
        await scope.Handoffs.AddAsync(stale, CancellationToken.None);
        await scope.Handoffs.AddAsync(other, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        var listed = await scope.Handoffs.ListByWorkspaceAsync(workspaceId, CancellationToken.None);
        listed.Should().HaveCount(2);
        listed.Should().Contain(item => item.Id == current.Id && item.Status == HandoffStatus.Current);
        listed.Should().Contain(item => item.Id == stale.Id && item.Status == HandoffStatus.Stale);
        listed.Should().NotContain(item => item.WorkspaceId == otherWorkspaceId);
    }

    /// <summary>
    /// Dois tenants não compartilham handoffs, e o índice impede dois Current do mesmo destino.
    /// </summary>
    [Fact]
    public async Task Handoffs_Should_IsolateTenants_AndRejectSecondCurrentDestination()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var connectionA = await CreateMigratedDatabaseAsync(tenantA, "Tenant_AgentsHandoffA");
        var connectionB = await CreateMigratedDatabaseAsync(tenantB, "Tenant_AgentsHandoffB");

        var workspaceId = Guid.NewGuid();
        var first = AgentHandoff.Open(
            workspaceId,
            Guid.NewGuid(),
            AgentKind.Strategist,
            AgentKind.PaidMeta,
            DateTime.UtcNow).Value;

        await using (var scopeA = OpenScope(connectionA, tenantA))
        {
            await scopeA.Handoffs.AddAsync(first, CancellationToken.None);
            await scopeA.UnitOfWork.CommitAsync(CancellationToken.None);
        }

        await using (var scopeB = OpenScope(connectionB, tenantB))
        {
            (await scopeB.Handoffs.GetByIdAsync(first.Id, CancellationToken.None)).Should().BeNull();
            (await scopeB.Handoffs.ListCurrentByWorkspaceAsync(workspaceId, CancellationToken.None))
                .Should().BeEmpty();
            (await scopeB.Handoffs.ListByWorkspaceAsync(workspaceId, CancellationToken.None))
                .Should().BeEmpty();
        }

        var duplicate = AgentHandoff.Open(
            workspaceId,
            Guid.NewGuid(),
            AgentKind.Strategist,
            AgentKind.PaidMeta,
            DateTime.UtcNow).Value;

        await using var conflict = OpenScope(connectionA, tenantA);
        await conflict.Handoffs.AddAsync(duplicate, CancellationToken.None);
        var commit = async () => await conflict.UnitOfWork.CommitAsync(CancellationToken.None);
        await commit.Should().ThrowAsync<DbUpdateException>();
    }

    /// <summary>
    /// Marcar o vigente como Stale e inserir o sucessor Current do mesmo destino commita na mesma transação.
    /// </summary>
    [Fact]
    public async Task Handoffs_Should_ReplaceCurrentDestination_InSameCommit()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateMigratedDatabaseAsync(tenantId);
        await using var scope = OpenScope(connectionString, tenantId);

        var workspaceId = Guid.NewGuid();
        var first = AgentHandoff.Open(
            workspaceId,
            Guid.NewGuid(),
            AgentKind.Strategist,
            AgentKind.SocialIdeation,
            DateTime.UtcNow).Value;
        await scope.Handoffs.AddAsync(first, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        await using var replace = OpenScope(connectionString, tenantId);
        var current = await replace.Handoffs.GetCurrentByWorkspaceAndDestinationAsync(
            workspaceId,
            AgentKind.SocialIdeation,
            CancellationToken.None);
        current.Should().NotBeNull();
        current!.MarkStale().IsSuccess.Should().BeTrue();
        await replace.Handoffs.UpdateAsync(current, CancellationToken.None);

        var successor = AgentHandoff.Open(
            workspaceId,
            Guid.NewGuid(),
            AgentKind.Strategist,
            AgentKind.SocialIdeation,
            DateTime.UtcNow).Value;
        await replace.Handoffs.AddAsync(successor, CancellationToken.None);
        await replace.UnitOfWork.CommitAsync(CancellationToken.None);

        var stored = await replace.Handoffs.GetCurrentByWorkspaceAndDestinationAsync(
            workspaceId,
            AgentKind.SocialIdeation,
            CancellationToken.None);
        stored.Should().NotBeNull();
        stored!.Id.Should().Be(successor.Id);
        (await replace.Handoffs.GetByIdAsync(first.Id, CancellationToken.None))!
            .Status.Should().Be(HandoffStatus.Stale);
    }

    /// <summary>
    /// Métodos do repositório respeitam cancelamento já solicitado, sem abrir o contexto.
    /// </summary>
    [Fact]
    public async Task HandoffRepository_Should_HonorAlreadyCanceledToken()
    {
        var resolver = new BlockingTenantConnectionResolver();
        var factory = new AgentsDbContextFactory(resolver);
        var accessor = new AgentsDbContextAccessor(factory);
        var handoffs = new AgentHandoffRepository(accessor);
        var canceled = new CancellationToken(canceled: true);
        var handoff = AgentHandoff.Open(
            Guid.NewGuid(),
            Guid.NewGuid(),
            AgentKind.Strategist,
            AgentKind.SocialIdeation,
            DateTime.UtcNow).Value;

        await AssertCanceledAsync(() => handoffs.GetByIdAsync(handoff.Id, canceled));
        await AssertCanceledAsync(() => handoffs.GetCurrentByWorkspaceAndDestinationAsync(
            handoff.WorkspaceId,
            handoff.DestinationKind,
            canceled));
        await AssertCanceledAsync(() => handoffs.ListCurrentByWorkspaceAsync(handoff.WorkspaceId, canceled));
        await AssertCanceledAsync(() => handoffs.ListByWorkspaceAsync(handoff.WorkspaceId, canceled));
        await AssertCanceledAsync(() => handoffs.AddAsync(handoff, canceled));
        await AssertCanceledAsync(() => handoffs.UpdateAsync(handoff, canceled));

        resolver.WasCalled.Should().BeFalse();
    }

    private async Task<string> CreateMigratedDatabaseAsync(Guid tenantId, string? databaseName = null)
    {
        databaseName ??= $"Tenant_AgentsHandoff_{Guid.NewGuid():N}";
        var connectionString = AgentsTestDatabase.WithDatabase(fixture.ConnectionString, databaseName);
        await AgentsTestDatabase.EnsureDatabaseCreatedAsync(connectionString);
        var migrator = new AgentsSchemaMigrator(new FakeTenantConnectionResolver(new Dictionary<Guid, string>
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
        var factory = new AgentsDbContextFactory(resolver);
        var accessor = new AgentsDbContextAccessor(factory);
        return new PersistenceScope(
            new AgentHandoffRepository(accessor),
            new AgentsUnitOfWork(accessor),
            accessor);
    }

    private static async Task AssertCanceledAsync(Func<Task> action)
    {
        var thrown = await action.Should().ThrowAsync<OperationCanceledException>();
        thrown.Which.Should().BeOfType<OperationCanceledException>();
    }

    private static async Task<List<string>> ReadTableNamesAsync(string connectionString, string schema)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT TABLE_NAME
            FROM INFORMATION_SCHEMA.TABLES
            WHERE TABLE_SCHEMA = @schema
            """;
        command.Parameters.AddWithValue("@schema", schema);
        var names = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    private static async Task<List<string>> ReadMigrationIdsAsync(string connectionString, string schema)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT MigrationId FROM [{schema}].[__EFMigrationsHistory]";
        var ids = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            ids.Add(reader.GetString(0));
        }

        return ids;
    }

    private sealed class PersistenceScope(
        IAgentHandoffRepository handoffs,
        IAgentsUnitOfWork unitOfWork,
        AgentsDbContextAccessor accessor) : IAsyncDisposable
    {
        public IAgentHandoffRepository Handoffs { get; } = handoffs;

        public IAgentsUnitOfWork UnitOfWork { get; } = unitOfWork;

        public ValueTask DisposeAsync() => accessor.DisposeAsync();
    }

    private sealed class BlockingTenantConnectionResolver : ITenantConnectionResolver
    {
        public bool WasCalled { get; private set; }

        public Task<Result<string>> ResolveConnectionStringAsync(
            Guid tenantId,
            CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            throw new InvalidOperationException("O contexto não deve ser aberto com token já cancelado.");
        }

        public Task<Result<string>> ResolveConnectionStringBySubdomainAsync(
            string subdomain,
            CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            throw new InvalidOperationException("O contexto não deve ser aberto com token já cancelado.");
        }

        public Task<Result<string>> ResolveCurrentTenantConnectionStringAsync(
            CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            throw new InvalidOperationException("O contexto não deve ser aberto com token já cancelado.");
        }

        public void InvalidateCache(Guid tenantId) => WasCalled = true;

        public void InvalidateCacheBySubdomain(string subdomain) => WasCalled = true;
    }
}
