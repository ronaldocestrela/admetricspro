using Agents.Application.Abstractions;
using Agents.Domain.Dossiers;
using Agents.Infrastructure.Persistence;
using Agents.Infrastructure.Persistence.Repositories;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace IntegrationTests.Agents;

/// <summary>
/// Testes de integração do repositório de <see cref="ClientDossier"/> e do commit versionado.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class ClientDossierRepositoryTests(SqlServerFixture fixture)
{
    /// <summary>
    /// Persiste a versão 1, substitui pela versão 2 e relê só a vigente, com o histórico intacto.
    /// </summary>
    [Fact]
    public async Task Repository_Should_RoundTripCurrent_AndKeepSupersededHistory()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateMigratedDatabaseAsync(tenantId);
        await using var scope = OpenScope(connectionString, tenantId);
        var workspaceId = Guid.NewGuid();

        var created = ClientDossier.Create(
            workspaceId,
            "https://cliente.example/oferta",
            "Consultoria de tráfego pago",
            "Agências de médio porte no Brasil",
            5000.25m,
            [AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds],
            "Brasil",
            "São Paulo",
            ["garantido"],
            ["Concorrente A"],
            ["resultado em 7 dias"]);
        created.IsSuccess.Should().BeTrue();

        await scope.Dossiers.AddAsync(created.Value, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        var current = await scope.Dossiers.GetCurrentByWorkspaceAsync(workspaceId, CancellationToken.None);
        current.Should().NotBeNull();
        current!.Id.Should().Be(created.Value.Id);
        current.Version.Should().Be(1);
        current.Status.Should().Be(DossierStatus.Current);
        current.SiteUrl.Should().Be("https://cliente.example/oferta");
        current.Offer.Should().Be("Consultoria de tráfego pago");
        current.Icp.Should().Be("Agências de médio porte no Brasil");
        current.MonthlyMediaBudget.Should().Be(5000.25m);
        current.Channels.Should().Equal(AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds);
        current.Market.Country.Should().Be("Brasil");
        current.Market.City.Should().Be("São Paulo");
        current.Restrictions.ForbiddenTerms.Should().Equal("garantido");
        current.Restrictions.Competitors.Should().Equal("Concorrente A");
        current.Restrictions.DisallowedClaims.Should().Equal("resultado em 7 dias");

        var replaced = current.Replace(
            "https://cliente.example/nova",
            "Oferta revisada",
            "Agências de médio porte no Brasil",
            0m,
            [],
            "Brasil",
            null,
            null,
            null,
            null);
        replaced.IsSuccess.Should().BeTrue();

        await scope.Dossiers.UpdateAsync(current, CancellationToken.None);
        await scope.Dossiers.AddAsync(replaced.Value, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        var successor = await scope.Dossiers.GetCurrentByWorkspaceAsync(workspaceId, CancellationToken.None);
        successor.Should().NotBeNull();
        successor!.Id.Should().Be(replaced.Value.Id);
        successor.Version.Should().Be(2);
        successor.Status.Should().Be(DossierStatus.Current);
        successor.Offer.Should().Be("Oferta revisada");
        successor.MonthlyMediaBudget.Should().Be(0m);
        successor.Channels.Should().BeEmpty();
        successor.Market.City.Should().BeNull();
        successor.Restrictions.ForbiddenTerms.Should().BeEmpty();

        await using var read = new AgentsDbContext(AgentsDbContext.CreateOptions(connectionString));
        var history = await read.ClientDossiers.AsNoTracking().OrderBy(dossier => dossier.Version).ToListAsync();
        history.Should().HaveCount(2);
        history[0].Status.Should().Be(DossierStatus.Superseded);
        history[0].Version.Should().Be(1);
        history[0].Offer.Should().Be("Consultoria de tráfego pago");
        history[0].Channels.Should().Equal(AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds);
        history[1].Status.Should().Be(DossierStatus.Current);
        history[1].Version.Should().Be(2);
    }

    /// <summary>
    /// Workspace sem revisão devolve nulo. Outro workspace não vê o dossiê alheio.
    /// </summary>
    [Fact]
    public async Task GetCurrent_Should_ReturnNullWhenMissing_AndIsolateWorkspaces()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await CreateMigratedDatabaseAsync(tenantId);
        await using var scope = OpenScope(connectionString, tenantId);

        (await scope.Dossiers.GetCurrentByWorkspaceAsync(Guid.NewGuid(), CancellationToken.None)).Should().BeNull();

        var workspaceId = Guid.NewGuid();
        var created = ClientDossier.Create(
            workspaceId,
            "https://cliente.example",
            "Oferta",
            "ICP",
            10m,
            [AcquisitionChannel.GoogleAds],
            "Brasil",
            null,
            null,
            null,
            null).Value;
        await scope.Dossiers.AddAsync(created, CancellationToken.None);
        await scope.UnitOfWork.CommitAsync(CancellationToken.None);

        (await scope.Dossiers.GetCurrentByWorkspaceAsync(workspaceId, CancellationToken.None)).Should().NotBeNull();
        (await scope.Dossiers.GetCurrentByWorkspaceAsync(Guid.NewGuid(), CancellationToken.None)).Should().BeNull();

        var listed = await scope.Dossiers.ListCurrentAsync(CancellationToken.None);
        listed.Should().ContainSingle(item => item.WorkspaceId == workspaceId && item.Status == DossierStatus.Current);
    }

    /// <summary>
    /// Token já cancelado interrompe o repositório e o commit antes de abrir o contexto.
    /// </summary>
    [Fact]
    public async Task Repository_Should_Throw_WhenCancellationTokenAlreadyCanceled()
    {
        var resolver = new BlockingTenantConnectionResolver();
        var factory = new AgentsDbContextFactory(resolver);
        var accessor = new AgentsDbContextAccessor(factory);
        var dossiers = new ClientDossierRepository(accessor);
        var unitOfWork = new AgentsUnitOfWork(accessor);
        var canceled = new CancellationToken(canceled: true);
        var dossier = ClientDossier.Create(
            Guid.NewGuid(),
            "https://cliente.example",
            "Oferta",
            "ICP",
            1m,
            [],
            "Brasil",
            null,
            null,
            null,
            null).Value;

        await AssertCanceledAsync(() => dossiers.GetCurrentByWorkspaceAsync(dossier.WorkspaceId, canceled));
        await AssertCanceledAsync(() => dossiers.AddAsync(dossier, canceled));
        await AssertCanceledAsync(() => dossiers.UpdateAsync(dossier, canceled));
        await AssertCanceledAsync(() => unitOfWork.CommitAsync(canceled));

        resolver.WasCalled.Should().BeFalse();
    }

    private async Task<string> CreateMigratedDatabaseAsync(Guid tenantId)
    {
        var databaseName = $"Tenant_AgentsDossier_{Guid.NewGuid():N}";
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
            new ClientDossierRepository(accessor),
            new AgentsUnitOfWork(accessor),
            accessor);
    }

    private static async Task AssertCanceledAsync(Func<Task> action)
    {
        var thrown = await action.Should().ThrowAsync<OperationCanceledException>();
        thrown.Which.Should().BeOfType<OperationCanceledException>();
    }

    private sealed class PersistenceScope(
        IClientDossierRepository dossiers,
        IAgentsUnitOfWork unitOfWork,
        AgentsDbContextAccessor accessor) : IAsyncDisposable
    {
        public IClientDossierRepository Dossiers { get; } = dossiers;

        public IAgentsUnitOfWork UnitOfWork { get; } = unitOfWork;

        public ValueTask DisposeAsync() => accessor.DisposeAsync();
    }

    /// <summary>
    /// Resolvedor que falha se o contexto for aberto. O teste de cancelamento não pode chegar aqui.
    /// </summary>
    private sealed class BlockingTenantConnectionResolver : ITenantConnectionResolver
    {
        public bool WasCalled { get; private set; }

        /// <inheritdoc />
        public Task<Result<string>> ResolveConnectionStringAsync(Guid tenantId, CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            throw new InvalidOperationException("O contexto não deve ser aberto com token já cancelado.");
        }

        /// <inheritdoc />
        public Task<Result<string>> ResolveConnectionStringBySubdomainAsync(string subdomain, CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            throw new InvalidOperationException("O contexto não deve ser aberto com token já cancelado.");
        }

        /// <inheritdoc />
        public Task<Result<string>> ResolveCurrentTenantConnectionStringAsync(CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            throw new InvalidOperationException("O contexto não deve ser aberto com token já cancelado.");
        }

        /// <inheritdoc />
        public void InvalidateCache(Guid tenantId) => WasCalled = true;

        /// <inheritdoc />
        public void InvalidateCacheBySubdomain(string subdomain) => WasCalled = true;
    }
}
