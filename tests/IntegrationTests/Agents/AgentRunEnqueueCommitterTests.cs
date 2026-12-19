using Agents.Application.Messaging;
using Agents.Domain.Runs;
using Agents.Infrastructure.Persistence;
using BuildingBlocks.Domain.Messaging;
using FluentAssertions;
using IntegrationTests.Infrastructure;
using Master.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace IntegrationTests.Agents;

/// <summary>
/// Prova que a corrida e a outbox compartilhada commitam na mesma transação do <see cref="AgentsDbContext"/>.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class AgentRunEnqueueCommitterTests(SqlServerFixture fixture)
{
    /// <summary>
    /// O committer grava as duas linhas e a outbox aparece na tabela <c>messaging</c> já existente.
    /// </summary>
    [Fact]
    public async Task CommitQueued_Should_PersistRunAndSharedOutbox()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateDatabaseWithOperationalAndAgentsSchemasAsync(tenantId);
        var run = AgentRun.Queue(Guid.NewGuid(), AgentKind.Seo, "commit-key", Guid.NewGuid()).Value;
        var outbox = AgentRunRequestedOutboxFactory.Create(tenantId, run, DateTime.UtcNow);
        outbox.IsSuccess.Should().BeTrue();

        await using (var scope = OpenScope(connectionString, tenantId))
        {
            var committed = await scope.Committer.CommitQueuedAsync(run, outbox.Value, CancellationToken.None);
            committed.IsSuccess.Should().BeTrue();
        }

        await using var agents = new AgentsDbContext(AgentsDbContext.CreateOptions(connectionString));
        (await agents.AgentRuns.CountAsync()).Should().Be(1);
        (await agents.IntegrationOutboxMessages.CountAsync(message => message.EventId == outbox.Value.EventId)).Should().Be(1);

        await using var operational = CreateOperationalContext(connectionString);
        (await operational.IntegrationOutboxMessages.CountAsync(message => message.EventId == outbox.Value.EventId)).Should().Be(1);
    }

    /// <summary>
    /// Rollback da transação que já gravou as duas linhas não deixa corrida nem outbox.
    /// </summary>
    [Fact]
    public async Task Rollback_Should_LeaveNeitherRunNorOutbox()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateDatabaseWithOperationalAndAgentsSchemasAsync(tenantId);
        var run = AgentRun.Queue(Guid.NewGuid(), AgentKind.Geo, "rollback-key", Guid.NewGuid()).Value;
        var outbox = AgentRunRequestedOutboxFactory.Create(tenantId, run, DateTime.UtcNow).Value;

        await using (var context = new AgentsDbContext(AgentsDbContext.CreateOptions(connectionString)))
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            await context.AgentRuns.AddAsync(run);
            await context.IntegrationOutboxMessages.AddAsync(outbox);
            await context.SaveChangesAsync();
            await transaction.RollbackAsync();
        }

        await using var verify = new AgentsDbContext(AgentsDbContext.CreateOptions(connectionString));
        (await verify.AgentRuns.CountAsync()).Should().Be(0);
        (await verify.IntegrationOutboxMessages.CountAsync()).Should().Be(0);
    }

    /// <summary>
    /// Falha de outbox no mesmo <c>SaveChanges</c> não persiste a corrida.
    /// </summary>
    [Fact]
    public async Task SaveChanges_QuandoOutboxRepeteEventId_NaoPersisteACorrida()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateDatabaseWithOperationalAndAgentsSchemasAsync(tenantId);
        var occurredAtUtc = DateTime.UtcNow;
        var eventId = Guid.NewGuid();
        var existing = IntegrationOutboxMessage.Create(
            Guid.NewGuid(),
            eventId,
            AgentsIntegrationMessageTypes.RunRequested,
            """{"eventId":"00000000-0000-0000-0000-000000000001","messageType":"agents.run.requested.v1","correlationId":"00000000-0000-0000-0000-000000000002","occurredOnUtc":"2026-12-18T00:00:00+00:00","tenantId":"00000000-0000-0000-0000-000000000003","payload":{"tenantId":"00000000-0000-0000-0000-000000000003","runId":"00000000-0000-0000-0000-000000000004"},"scope":"Operational"}""",
            tenantId,
            occurredAtUtc).Value;

        await using (var seed = new AgentsDbContext(AgentsDbContext.CreateOptions(connectionString)))
        {
            await seed.IntegrationOutboxMessages.AddAsync(existing);
            await seed.SaveChangesAsync();
        }

        var run = AgentRun.Queue(Guid.NewGuid(), AgentKind.PaidMeta, "conflict-key", Guid.NewGuid()).Value;
        var duplicate = IntegrationOutboxMessage.Create(
            Guid.NewGuid(),
            eventId,
            AgentsIntegrationMessageTypes.RunRequested,
            existing.PayloadJson,
            tenantId,
            occurredAtUtc).Value;

        await using (var context = new AgentsDbContext(AgentsDbContext.CreateOptions(connectionString)))
        {
            await context.AgentRuns.AddAsync(run);
            await context.IntegrationOutboxMessages.AddAsync(duplicate);
            var act = () => context.SaveChangesAsync();
            await act.Should().ThrowAsync<DbUpdateException>();
        }

        await using var verify = new AgentsDbContext(AgentsDbContext.CreateOptions(connectionString));
        (await verify.AgentRuns.CountAsync()).Should().Be(0);
        (await verify.IntegrationOutboxMessages.CountAsync()).Should().Be(1);
    }

    private async Task<string> CreateDatabaseWithOperationalAndAgentsSchemasAsync(Guid tenantId)
    {
        var connectionString = AgentsTestDatabase.WithDatabase(
            fixture.ConnectionString,
            $"Tenant_AgentsOutbox_{Guid.NewGuid():N}");
        await AgentsTestDatabase.EnsureDatabaseCreatedAsync(connectionString);

        await using (var operational = CreateOperationalContext(connectionString))
        {
            await operational.Database.MigrateAsync();
        }

        var migrator = new AgentsSchemaMigrator(new FakeTenantConnectionResolver(new Dictionary<Guid, string>
        {
            [tenantId] = connectionString,
        }));
        var applied = await migrator.ApplyAsync(connectionString, CancellationToken.None);
        applied.IsSuccess.Should().BeTrue(applied.IsFailure ? applied.Error.Description : string.Empty);
        return connectionString;
    }

    private static TenantOperationalDbContext CreateOperationalContext(string connectionString) =>
        new(new DbContextOptionsBuilder<TenantOperationalDbContext>()
            .UseSqlServer(connectionString)
            .ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning))
            .Options);

    private static CommitterScope OpenScope(string connectionString, Guid tenantId)
    {
        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string>
        {
            [tenantId] = connectionString,
        });
        resolver.SetCurrentTenant(tenantId);
        var accessor = new AgentsDbContextAccessor(new AgentsDbContextFactory(resolver));
        return new CommitterScope(new AgentRunEnqueueCommitter(accessor, new AgentsUnitOfWork(accessor)), accessor);
    }

    private sealed class CommitterScope(AgentRunEnqueueCommitter committer, AgentsDbContextAccessor accessor) : IAsyncDisposable
    {
        public AgentRunEnqueueCommitter Committer { get; } = committer;

        public ValueTask DisposeAsync() => accessor.DisposeAsync();
    }
}
