using Agents.Application.Messaging;
using Agents.Domain.Runs;
using Agents.Infrastructure.Persistence;
using Agents.Infrastructure.Persistence.Repositories;
using BuildingBlocks.Domain.Messaging;
using BuildingBlocks.Domain.Primitives;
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
            var committed = await scope.Committer.CommitQueuedAsync(run, outbox.Value, [], CancellationToken.None);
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
    /// Duas linhas <c>Queued</c> da mesma chave não podem coexistir. A segunda falha e só a primeira permanece.
    /// </summary>
    [Fact]
    public async Task CommitQueued_QuandoJaExisteQueuedDaMesmaChave_DeveFalharSemSegundaLinha()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateDatabaseWithOperationalAndAgentsSchemasAsync(tenantId);
        var workspaceId = Guid.NewGuid();
        const string key = "active-key";
        var first = AgentRun.Queue(workspaceId, AgentKind.Seo, key, Guid.NewGuid()).Value;
        var second = AgentRun.Queue(workspaceId, AgentKind.Seo, key, Guid.NewGuid()).Value;
        var firstOutbox = AgentRunRequestedOutboxFactory.Create(tenantId, first, DateTime.UtcNow).Value;
        var secondOutbox = AgentRunRequestedOutboxFactory.Create(tenantId, second, DateTime.UtcNow).Value;

        await using (var scope = OpenScope(connectionString, tenantId))
        {
            var committed = await scope.Committer.CommitQueuedAsync(first, firstOutbox, [], CancellationToken.None);
            committed.IsSuccess.Should().BeTrue();
        }

        await using (var scope = OpenScope(connectionString, tenantId))
        {
            var conflict = await scope.Committer.CommitQueuedAsync(second, secondOutbox, [], CancellationToken.None);
            conflict.IsFailure.Should().BeTrue();
            conflict.Error.Should().BeOfType<AgentRunInProgressError>().Which.RunId.Should().Be(first.Id);
        }

        await using var verify = new AgentsDbContext(AgentsDbContext.CreateOptions(connectionString));
        (await verify.AgentRuns.CountAsync(run => run.IdempotencyKey == key)).Should().Be(1);
        (await verify.AgentRuns.SingleAsync(run => run.IdempotencyKey == key)).Id.Should().Be(first.Id);
        (await verify.IntegrationOutboxMessages.CountAsync()).Should().Be(1);
    }

    /// <summary>
    /// Uma linha <c>Failed</c> e uma <c>Queued</c> da mesma chave coexistem: o retry abre outra tentativa.
    /// </summary>
    [Fact]
    public async Task CommitQueued_QuandoUltimaEstaFailed_DevePermitirNovaQueuedDaMesmaChave()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateDatabaseWithOperationalAndAgentsSchemasAsync(tenantId);
        var workspaceId = Guid.NewGuid();
        const string key = "retry-key";
        var failed = AgentRun.Queue(workspaceId, AgentKind.Seo, key, Guid.NewGuid(), attempt: 1).Value;
        failed.MarkRunning().IsSuccess.Should().BeTrue();
        failed.Fail(Error.Failure("Agents.ProposalInvalid", "payload vazio")).IsSuccess.Should().BeTrue();

        await using (var seed = new AgentsDbContext(AgentsDbContext.CreateOptions(connectionString)))
        {
            await seed.AgentRuns.AddAsync(failed);
            await seed.SaveChangesAsync();
        }

        var retry = AgentRun.Queue(workspaceId, AgentKind.Seo, key, Guid.NewGuid(), attempt: 2).Value;
        var outbox = AgentRunRequestedOutboxFactory.Create(tenantId, retry, DateTime.UtcNow).Value;

        await using (var scope = OpenScope(connectionString, tenantId))
        {
            var committed = await scope.Committer.CommitQueuedAsync(retry, outbox, [], CancellationToken.None);
            committed.IsSuccess.Should().BeTrue();
        }

        await using var verify = new AgentsDbContext(AgentsDbContext.CreateOptions(connectionString));
        (await verify.AgentRuns.CountAsync(run => run.IdempotencyKey == key)).Should().Be(2);
        (await verify.AgentRuns.CountAsync(run => run.IdempotencyKey == key && run.Status == AgentRunStatus.Queued)).Should().Be(1);
        (await verify.AgentRuns.CountAsync(run => run.IdempotencyKey == key && run.Status == AgentRunStatus.Failed)).Should().Be(1);
    }

    /// <summary>
    /// Uma linha <c>Succeeded</c> e uma <c>Queued</c> da mesma chave coexistem no banco.
    /// O replay de sucesso continua sendo regra do handler, não do índice.
    /// </summary>
    [Fact]
    public async Task CommitQueued_QuandoUltimaEstaSucceeded_DevePermitirNovaQueuedDaMesmaChave()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateDatabaseWithOperationalAndAgentsSchemasAsync(tenantId);
        var workspaceId = Guid.NewGuid();
        const string key = "succeeded-key";
        var succeeded = AgentRun.Queue(workspaceId, AgentKind.Geo, key, Guid.NewGuid(), attempt: 1).Value;
        succeeded.MarkRunning().IsSuccess.Should().BeTrue();
        succeeded.Complete().IsSuccess.Should().BeTrue();

        await using (var seed = new AgentsDbContext(AgentsDbContext.CreateOptions(connectionString)))
        {
            await seed.AgentRuns.AddAsync(succeeded);
            await seed.SaveChangesAsync();
        }

        var next = AgentRun.Queue(workspaceId, AgentKind.Geo, key, Guid.NewGuid(), attempt: 2).Value;
        var outbox = AgentRunRequestedOutboxFactory.Create(tenantId, next, DateTime.UtcNow).Value;

        await using (var scope = OpenScope(connectionString, tenantId))
        {
            var committed = await scope.Committer.CommitQueuedAsync(next, outbox, [], CancellationToken.None);
            committed.IsSuccess.Should().BeTrue();
        }

        await using var verify = new AgentsDbContext(AgentsDbContext.CreateOptions(connectionString));
        (await verify.AgentRuns.CountAsync(run => run.IdempotencyKey == key)).Should().Be(2);
        (await verify.AgentRuns.CountAsync(run => run.IdempotencyKey == key && run.Status == AgentRunStatus.Succeeded)).Should().Be(1);
        (await verify.AgentRuns.CountAsync(run => run.IdempotencyKey == key && run.Status == AgentRunStatus.Queued)).Should().Be(1);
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
        return new CommitterScope(
            new AgentRunEnqueueCommitter(
                accessor,
                new AgentsUnitOfWork(accessor),
                new AgentRunRepository(accessor)),
            accessor);
    }

    private sealed class CommitterScope(AgentRunEnqueueCommitter committer, AgentsDbContextAccessor accessor) : IAsyncDisposable
    {
        public AgentRunEnqueueCommitter Committer { get; } = committer;

        public ValueTask DisposeAsync() => accessor.DisposeAsync();
    }
}
