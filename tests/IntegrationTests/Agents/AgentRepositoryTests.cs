using Agents.Application.Abstractions;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using Agents.Infrastructure.Persistence;
using Agents.Infrastructure.Persistence.Repositories;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace IntegrationTests.Agents;

/// <summary>
/// Testes de integração dos repositórios de execução e proposta e do commit.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class AgentRepositoryTests(SqlServerFixture fixture)
{
    /// <summary>
    /// Persiste uma execução, atualiza o status e relê o agregado.
    /// </summary>
    [Fact]
    public async Task RunRepository_Should_Add_Update_And_Read()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateMigratedDatabaseAsync(tenantId);
        await using var scope = OpenScope(connectionString, tenantId);

        var missing = await scope.Runs.GetByIdAsync(Guid.NewGuid(), CancellationToken.None);
        missing.Should().BeNull();

        var queued = AgentRun.Queue(Guid.NewGuid(), AgentKind.Geo, "run-key", Guid.NewGuid());
        queued.IsSuccess.Should().BeTrue();
        var run = queued.Value;

        await scope.Runs.AddAsync(run, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        var stored = await scope.Runs.GetByIdAsync(run.Id, CancellationToken.None);
        stored.Should().NotBeNull();
        stored!.Status.Should().Be(AgentRunStatus.Queued);

        stored.MarkRunning().IsSuccess.Should().BeTrue();
        await scope.Runs.UpdateAsync(stored, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        var updated = await scope.Runs.GetByIdAsync(run.Id, CancellationToken.None);
        updated.Should().NotBeNull();
        updated!.Status.Should().Be(AgentRunStatus.Running);
        updated.Attempt.Should().Be(1);
    }

    /// <summary>
    /// Persiste a proposta e a decisão humana na tabela própria.
    /// </summary>
    [Fact]
    public async Task ProposalRepository_Should_PersistApprovalDecision()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateMigratedDatabaseAsync(tenantId);
        await using var scope = OpenScope(connectionString, tenantId);

        var created = AgentProposal.Create(Guid.NewGuid(), AgentKind.Strategist, Guid.NewGuid(), """{"ok":true}""");
        created.IsSuccess.Should().BeTrue();
        var proposal = created.Value;

        await scope.Proposals.AddAsync(proposal, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        var pending = await scope.Proposals.GetByIdAsync(proposal.Id, CancellationToken.None);
        pending.Should().NotBeNull();
        pending!.Status.Should().Be(ProposalStatus.PendingApproval);
        pending.Decision.Should().BeNull();
        pending.PayloadJson.Should().Be("""{"ok":true}""");

        var byRun = await scope.Proposals.GetByRunIdAsync(proposal.RunId, CancellationToken.None);
        byRun.Should().NotBeNull();
        byRun!.Id.Should().Be(proposal.Id);
        byRun.Status.Should().Be(ProposalStatus.PendingApproval);
        byRun.Version.Should().Be(1);

        var missingRun = await scope.Proposals.GetByRunIdAsync(Guid.NewGuid(), CancellationToken.None);
        missingRun.Should().BeNull();

        var decidedAtUtc = new DateTime(2026, 12, 16, 18, 0, 0, DateTimeKind.Utc);
        var userId = Guid.NewGuid();
        var decision = pending.Approve(userId, decidedAtUtc, "segue");
        decision.IsSuccess.Should().BeTrue();

        await scope.Proposals.UpdateAsync(pending, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        var approved = await scope.Proposals.GetByIdAsync(proposal.Id, CancellationToken.None);
        approved.Should().NotBeNull();
        approved!.Status.Should().Be(ProposalStatus.Approved);
        approved.Version.Should().Be(1);
        approved.Decision.Should().NotBeNull();
        approved.Decision!.ProposalId.Should().Be(proposal.Id);
        approved.Decision.DecidedByUserId.Should().Be(userId);
        approved.Decision.DecidedAtUtc.Should().Be(decidedAtUtc);
        approved.Decision.DecidedAtUtc.Kind.Should().Be(DateTimeKind.Utc);
        approved.Decision.Comment.Should().Be("segue");
    }

    /// <summary>
    /// Conta execuções do workspace e só propostas ainda pendentes de aprovação.
    /// </summary>
    [Fact]
    public async Task Repositories_Should_CountRunsAndPendingApprovalsByWorkspace()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateMigratedDatabaseAsync(tenantId);
        await using var scope = OpenScope(connectionString, tenantId);

        var workspaceId = Guid.NewGuid();
        var otherWorkspaceId = Guid.NewGuid();
        var run = AgentRun.Queue(workspaceId, AgentKind.Seo, "count-key", Guid.NewGuid()).Value;
        var pending = AgentProposal.Create(workspaceId, AgentKind.Seo, run.Id, "{}").Value;
        var approved = AgentProposal.Create(workspaceId, AgentKind.Seo, run.Id, "{}").Value;
        approved.Approve(Guid.NewGuid(), DateTime.UtcNow, null).IsSuccess.Should().BeTrue();

        await scope.Runs.AddAsync(run, CancellationToken.None);
        await scope.Proposals.AddAsync(pending, CancellationToken.None);
        await scope.Proposals.AddAsync(approved, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        (await scope.Runs.CountByWorkspaceAsync(workspaceId, CancellationToken.None)).Should().Be(1);
        (await scope.Runs.CountByWorkspaceAsync(otherWorkspaceId, CancellationToken.None)).Should().Be(0);
        (await scope.Proposals.CountByWorkspaceAndStatusAsync(
            workspaceId,
            ProposalStatus.PendingApproval,
            CancellationToken.None)).Should().Be(1);
        (await scope.Proposals.CountByWorkspaceAndStatusAsync(
            otherWorkspaceId,
            ProposalStatus.PendingApproval,
            CancellationToken.None)).Should().Be(0);
    }

    /// <summary>
    /// Lista as execuções do workspace e ignora outro workspace do mesmo tenant.
    /// </summary>
    [Fact]
    public async Task RunRepository_Should_ListByWorkspace()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateMigratedDatabaseAsync(tenantId);
        await using var scope = OpenScope(connectionString, tenantId);

        var workspaceId = Guid.NewGuid();
        var otherWorkspaceId = Guid.NewGuid();
        var first = AgentRun.Queue(workspaceId, AgentKind.Seo, "list-a", Guid.NewGuid()).Value;
        var second = AgentRun.Queue(workspaceId, AgentKind.Geo, "list-b", Guid.NewGuid()).Value;
        var other = AgentRun.Queue(otherWorkspaceId, AgentKind.Seo, "list-other", Guid.NewGuid()).Value;

        await scope.Runs.AddAsync(first, CancellationToken.None);
        await scope.Runs.AddAsync(second, CancellationToken.None);
        await scope.Runs.AddAsync(other, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        var listed = await scope.Runs.ListByWorkspaceAsync(workspaceId, CancellationToken.None);
        listed.Should().HaveCount(2);
        listed.Should().Contain(item => item.Id == first.Id);
        listed.Should().Contain(item => item.Id == second.Id);
        listed.Should().NotContain(item => item.WorkspaceId == otherWorkspaceId);

        (await scope.Runs.ListByWorkspaceAsync(Guid.NewGuid(), CancellationToken.None)).Should().BeEmpty();
    }

    /// <summary>
    /// Lista só propostas pendentes do workspace e ignora aprovadas e outro workspace.
    /// </summary>
    [Fact]
    public async Task ProposalRepository_Should_ListPendingByWorkspace()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateMigratedDatabaseAsync(tenantId);
        await using var scope = OpenScope(connectionString, tenantId);

        var workspaceId = Guid.NewGuid();
        var otherWorkspaceId = Guid.NewGuid();
        var pending = AgentProposal.Create(workspaceId, AgentKind.Seo, Guid.NewGuid(), """{"pending":true}""").Value;
        var approved = AgentProposal.Create(workspaceId, AgentKind.Geo, Guid.NewGuid(), """{"ok":true}""").Value;
        approved.Approve(Guid.NewGuid(), DateTime.UtcNow, null).IsSuccess.Should().BeTrue();
        var other = AgentProposal.Create(otherWorkspaceId, AgentKind.Seo, Guid.NewGuid(), """{"other":true}""").Value;

        await scope.Proposals.AddAsync(pending, CancellationToken.None);
        await scope.Proposals.AddAsync(approved, CancellationToken.None);
        await scope.Proposals.AddAsync(other, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        var listed = await scope.Proposals.ListPendingByWorkspaceAsync(workspaceId, CancellationToken.None);
        listed.Should().ContainSingle(item => item.Id == pending.Id);
        listed.Should().NotContain(item => item.Id == approved.Id);
        listed.Should().NotContain(item => item.WorkspaceId == otherWorkspaceId);

        (await scope.Proposals.ListPendingByWorkspaceAsync(Guid.NewGuid(), CancellationToken.None)).Should().BeEmpty();
    }

    /// <summary>
    /// Lê a aprovada vigente e impede duas Approved do mesmo workspace e kind.
    /// </summary>
    [Fact]
    public async Task ProposalRepository_Should_ReadCurrentApprovedAndRejectSecondApproved()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateMigratedDatabaseAsync(tenantId);
        await using var scope = OpenScope(connectionString, tenantId);

        var workspaceId = Guid.NewGuid();
        var first = AgentProposal.Create(workspaceId, AgentKind.Seo, Guid.NewGuid(), """{"v":1}""").Value;
        first.Approve(Guid.NewGuid(), DateTime.UtcNow, "primeira").IsSuccess.Should().BeTrue();
        var geo = AgentProposal.Create(workspaceId, AgentKind.Geo, Guid.NewGuid(), """{"v":1}""").Value;
        geo.Approve(Guid.NewGuid(), DateTime.UtcNow, "geo").IsSuccess.Should().BeTrue();

        await scope.Proposals.AddAsync(first, CancellationToken.None);
        await scope.Proposals.AddAsync(geo, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        var current = await scope.Proposals.GetCurrentApprovedByWorkspaceAndKindAsync(
            workspaceId,
            AgentKind.Seo,
            CancellationToken.None);
        current.Should().NotBeNull();
        current!.Id.Should().Be(first.Id);

        var listed = await scope.Proposals.ListApprovedByWorkspaceAndKindAsync(
            workspaceId,
            AgentKind.Seo,
            CancellationToken.None);
        listed.Should().ContainSingle(item => item.Id == first.Id);

        var missing = await scope.Proposals.GetCurrentApprovedByWorkspaceAndKindAsync(
            workspaceId,
            AgentKind.Strategist,
            CancellationToken.None);
        missing.Should().BeNull();

        await using var conflictScope = OpenScope(connectionString, tenantId);
        var second = AgentProposal.Create(workspaceId, AgentKind.Seo, Guid.NewGuid(), """{"v":1}""").Value;
        second.Approve(Guid.NewGuid(), DateTime.UtcNow, "segunda").IsSuccess.Should().BeTrue();
        await conflictScope.Proposals.AddAsync(second, CancellationToken.None);
        var duplicate = async () => await conflictScope.UnitOfWork.CommitAsync(CancellationToken.None);
        await duplicate.Should().ThrowAsync<DbUpdateException>();
    }

    /// <summary>
    /// A leitura da chave devolve a execução de maior tentativa.
    /// </summary>
    [Fact]
    public async Task RunRepository_Should_ReturnLatestAttemptForIdempotencyKey()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateMigratedDatabaseAsync(tenantId);
        await using var scope = OpenScope(connectionString, tenantId);

        var workspaceId = Guid.NewGuid();
        var correlationId = Guid.NewGuid();
        const string key = "same-key";
        var older = AgentRun.Queue(workspaceId, AgentKind.Seo, key, correlationId, attempt: 1).Value;
        older.MarkRunning().IsSuccess.Should().BeTrue();
        older.Fail(Error.Failure("Agents.ProposalInvalid", "payload vazio")).IsSuccess.Should().BeTrue();
        var newer = AgentRun.Queue(workspaceId, AgentKind.Seo, key, correlationId, attempt: 3).Value;
        var otherKey = AgentRun.Queue(workspaceId, AgentKind.Seo, "other-key", correlationId, attempt: 9).Value;

        await scope.Runs.AddAsync(older, CancellationToken.None);
        await scope.Runs.AddAsync(newer, CancellationToken.None);
        await scope.Runs.AddAsync(otherKey, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        var latest = await scope.Runs.GetLatestByIdempotencyKeyAsync(
            workspaceId,
            AgentKind.Seo,
            key,
            CancellationToken.None);

        latest.Should().NotBeNull();
        latest!.Id.Should().Be(newer.Id);
        latest.Attempt.Should().Be(3);
    }

    /// <summary>
    /// Falha ao abrir o contexto não pode parecer ausência de execução.
    /// </summary>
    [Fact]
    public async Task RunRepository_WhenContextResolutionFails_ShouldNotReturnNullAsMissing()
    {
        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string>());
        resolver.SetCurrentTenant(Guid.NewGuid());
        var accessor = new AgentsDbContextAccessor(new AgentsDbContextFactory(resolver));
        var runs = new AgentRunRepository(accessor);
        var run = AgentRun.Queue(Guid.NewGuid(), AgentKind.Seo, "missing-context", Guid.NewGuid()).Value;

        var getById = async () => await runs.GetByIdAsync(run.Id, CancellationToken.None);
        var getLatest = async () => await runs.GetLatestByIdempotencyKeyAsync(
            run.WorkspaceId,
            run.Kind,
            run.IdempotencyKey,
            CancellationToken.None);

        await getById.Should().ThrowAsync<InvalidOperationException>();
        await getLatest.Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>
    /// Token já cancelado interrompe o repositório e o commit antes de abrir o contexto.
    /// </summary>
    [Fact]
    public async Task Repositories_Should_Throw_WhenCancellationTokenAlreadyCanceled()
    {
        var resolver = new BlockingTenantConnectionResolver();
        var factory = new AgentsDbContextFactory(resolver);
        var accessor = new AgentsDbContextAccessor(factory);
        var runs = new AgentRunRepository(accessor);
        var proposals = new AgentProposalRepository(accessor);
        var unitOfWork = new AgentsUnitOfWork(accessor);
        var canceled = new CancellationToken(canceled: true);

        var run = AgentRun.Queue(Guid.NewGuid(), AgentKind.Seo, "canceled", Guid.NewGuid()).Value;
        var proposal = AgentProposal.Create(Guid.NewGuid(), AgentKind.Seo, Guid.NewGuid(), "{}").Value;

        await AssertCanceledAsync(() => runs.GetByIdAsync(run.Id, canceled));
        await AssertCanceledAsync(() => runs.GetLatestByIdempotencyKeyAsync(
            run.WorkspaceId,
            run.Kind,
            run.IdempotencyKey,
            canceled));
        await AssertCanceledAsync(() => runs.AddAsync(run, canceled));
        await AssertCanceledAsync(() => runs.UpdateAsync(run, canceled));
        await AssertCanceledAsync(() => proposals.GetByIdAsync(proposal.Id, canceled));
        await AssertCanceledAsync(() => proposals.GetByRunIdAsync(proposal.RunId, canceled));
        await AssertCanceledAsync(() => proposals.AddAsync(proposal, canceled));
        await AssertCanceledAsync(() => proposals.UpdateAsync(proposal, canceled));
        await AssertCanceledAsync(() => runs.CountByWorkspaceAsync(Guid.NewGuid(), canceled));
        await AssertCanceledAsync(() => proposals.CountByWorkspaceAndStatusAsync(
            Guid.NewGuid(),
            ProposalStatus.PendingApproval,
            canceled));
        await AssertCanceledAsync(() => proposals.ListApprovedByWorkspaceAndKindAsync(
            Guid.NewGuid(),
            AgentKind.Seo,
            canceled));
        await AssertCanceledAsync(() => proposals.GetCurrentApprovedByWorkspaceAndKindAsync(
            Guid.NewGuid(),
            AgentKind.Seo,
            canceled));
        await AssertCanceledAsync(() => runs.ListByWorkspaceAsync(Guid.NewGuid(), canceled));
        await AssertCanceledAsync(() => proposals.ListPendingByWorkspaceAsync(Guid.NewGuid(), canceled));
        await AssertCanceledAsync(() => unitOfWork.CommitAsync(canceled));

        resolver.WasCalled.Should().BeFalse();
    }

    private async Task<string> CreateMigratedDatabaseAsync(Guid tenantId)
    {
        var databaseName = $"Tenant_AgentsRepo_{Guid.NewGuid():N}";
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
            new AgentRunRepository(accessor),
            new AgentProposalRepository(accessor),
            new AgentsUnitOfWork(accessor),
            accessor);
    }

    private static async Task AssertCanceledAsync(Func<Task> action)
    {
        var thrown = await action.Should().ThrowAsync<OperationCanceledException>();
        thrown.Which.Should().BeOfType<OperationCanceledException>();
    }

    private sealed class PersistenceScope(
        IAgentRunRepository runs,
        IAgentProposalRepository proposals,
        IAgentsUnitOfWork unitOfWork,
        AgentsDbContextAccessor accessor) : IAsyncDisposable
    {
        public IAgentRunRepository Runs { get; } = runs;

        public IAgentProposalRepository Proposals { get; } = proposals;

        public IAgentsUnitOfWork UnitOfWork { get; } = unitOfWork;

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
