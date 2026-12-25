using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using Master.Application.Repositories;
using Master.Domain.Plans;
using Master.Domain.Tenants;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Tenants.Application.Persistence;
using Tenants.Application.Workspaces.Repositories;
using WebApi.Models;
using Xunit;

namespace AcceptanceTests.Endpoints;

/// <summary>
/// Testes de aceitação para os endpoints de gestão de clientes/workspaces (/api/v1/workspaces).
/// </summary>
public sealed class WorkspacesEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private static readonly Guid TestTenantId = Guid.NewGuid();
    private const string ValidCpf = "123.456.789-09";

    /// <summary>
    /// Inicializa a suíte de testes com a fábrica de aplicação Web.
    /// </summary>
    /// <param name="factory">Fábrica de aplicação Web.</param>
    public WorkspacesEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Valida que POST /api/v1/workspaces cria com sucesso o workspace e retorna 201 Created com cabeçalho Location.
    /// </summary>
    [Fact]
    public async Task CreateWorkspace_ComDadosValidos_DeveRetornarCreatedELocation()
    {
        // Arrange
        var fakeRepo = new FakeWorkspaceRepository();
        var fakeUow = new FakeTenantUnitOfWork();
        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            { ["TenantJwt:SecretKey"] = JwtTestKey }));
            builder.ConfigureServices(services =>
            {
                services.AddScoped<Tenants.Application.Rbac.Services.IPermissionEvaluator>(sp => ActivatorUtilities.CreateInstance<TestPermissionEvaluator>(sp));
                services.AddScoped<Tenants.Application.Squads.Services.IUserPortfolioService>(sp => ActivatorUtilities.CreateInstance<TestPortfolio>(sp));
                services.AddScoped<IWorkspaceRepository>(_ => fakeRepo);
                services.AddScoped<ITenantUnitOfWork>(_ => fakeUow);
                services.AddScoped<ITenantRepository>(_ => new FakeTenantRepository());
                services.AddScoped<IPlanRepository>(_ => new FakePlanRepository(maxWorkspaces: 3));
            });
        }).CreateClient();

        client.DefaultRequestHeaders.Add("X-Tenant-Id", TestTenantId.ToString());
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateJwt());

        var request = new CreateWorkspaceApiRequest("Cliente Beta LTDA", ValidCpf, 5000m, "E-commerce");

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/workspaces", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();
        response.Headers.Location!.ToString().ToLowerInvariant().Should().Contain("/api/v1/workspaces/");

        var content = await response.Content.ReadAsStringAsync();
        var jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var envelope = JsonSerializer.Deserialize<WorkspaceResultEnvelope<Guid>>(content, jsonOptions);

        envelope.Should().NotBeNull();
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.Should().NotBeEmpty();
    }

    /// <summary>
    /// Valida que POST /api/v1/workspaces retorna BadRequest quando a cota de workspaces foi excedida.
    /// </summary>
    [Fact]
    public async Task CreateWorkspace_QuandoCotaExcedida_DeveRetornarBadRequest()
    {
        // Arrange
        var fakeRepo = new FakeWorkspaceRepository();
        // Simula 3 workspaces ativos existentes
        for (int i = 0; i < 3; i++)
        {
            var w = Workspace.Create(Guid.NewGuid(), $"Cliente {i}", ValidCpf, 1000m, "Varejo").Value;
            fakeRepo.Items.Add(w);
        }

        var fakeUow = new FakeTenantUnitOfWork();

        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            { ["TenantJwt:SecretKey"] = JwtTestKey }));
            builder.ConfigureServices(services =>
            {
                services.AddScoped<Tenants.Application.Rbac.Services.IPermissionEvaluator>(sp => ActivatorUtilities.CreateInstance<TestPermissionEvaluator>(sp));
                services.AddScoped<Tenants.Application.Squads.Services.IUserPortfolioService>(sp => ActivatorUtilities.CreateInstance<TestPortfolio>(sp));
                services.AddScoped<IWorkspaceRepository>(_ => fakeRepo);
                services.AddScoped<ITenantUnitOfWork>(_ => fakeUow);
                services.AddScoped<ITenantRepository>(_ => new FakeTenantRepository());
                services.AddScoped<IPlanRepository>(_ => new FakePlanRepository(maxWorkspaces: 3));
            });
        }).CreateClient();

        client.DefaultRequestHeaders.Add("X-Tenant-Id", TestTenantId.ToString());
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateJwt());

        var request = new CreateWorkspaceApiRequest("Cliente Excedente", ValidCpf, 5000m, "Varejo");

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/workspaces", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("Workspace.QuotaExceeded");
    }

    /// <summary>
    /// Valida que GET /api/v1/workspaces retorna a lista de workspaces com status HTTP 200 OK.
    /// </summary>
    [Fact]
    public async Task GetWorkspaces_DeveRetornarOkComLista()
    {
        // Arrange
        var fakeRepo = new FakeWorkspaceRepository();
        var w1 = Workspace.Create(Guid.NewGuid(), "Cliente Listagem", ValidCpf, 1000m, "Varejo").Value;
        fakeRepo.Items.Add(w1);

        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            { ["TenantJwt:SecretKey"] = JwtTestKey }));
            builder.ConfigureServices(services =>
            {
                services.AddScoped<Tenants.Application.Rbac.Services.IPermissionEvaluator>(sp => ActivatorUtilities.CreateInstance<TestPermissionEvaluator>(sp));
                services.AddScoped<Tenants.Application.Squads.Services.IUserPortfolioService>(sp => ActivatorUtilities.CreateInstance<TestPortfolio>(sp));
                services.AddScoped<IWorkspaceRepository>(_ => fakeRepo);
            });
        }).CreateClient();

        client.DefaultRequestHeaders.Add("X-Tenant-Id", TestTenantId.ToString());
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateJwt());

        // Act
        var response = await client.GetAsync("/api/v1/workspaces");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("Cliente Listagem");
    }

    /// <summary>
    /// Valida que GET /api/v1/workspaces/{id} retorna NotFound caso o identificador não exista.
    /// </summary>
    [Fact]
    public async Task GetWorkspaceById_QuandoInexistente_DeveRetornarNotFound()
    {
        // Arrange
        var fakeRepo = new FakeWorkspaceRepository();

        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            { ["TenantJwt:SecretKey"] = JwtTestKey }));
            builder.ConfigureServices(services =>
            {
                services.AddScoped<Tenants.Application.Rbac.Services.IPermissionEvaluator>(sp => ActivatorUtilities.CreateInstance<TestPermissionEvaluator>(sp));
                services.AddScoped<Tenants.Application.Squads.Services.IUserPortfolioService>(sp => ActivatorUtilities.CreateInstance<TestPortfolio>(sp));
                services.AddScoped<IWorkspaceRepository>(_ => fakeRepo);
            });
        }).CreateClient();

        client.DefaultRequestHeaders.Add("X-Tenant-Id", TestTenantId.ToString());
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateJwt());

        // Act
        var response = await client.GetAsync($"/api/v1/workspaces/{Guid.NewGuid()}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private const string JwtTestKey = "workspaces-only-test-jwt-key-minimum-32-characters";
    private static string CreateJwt() => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
        issuer: "AdMetricsPro.Tenants", audience: "AdMetricsPro.ClientApp",
        claims: [new Claim("sub", Guid.NewGuid().ToString()), new Claim("tenant_id", TestTenantId.ToString())],
        expires: DateTime.UtcNow.AddMinutes(10), signingCredentials: new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(JwtTestKey)), SecurityAlgorithms.HmacSha256)));

    private sealed class TestPermissionEvaluator : Tenants.Application.Rbac.Services.IPermissionEvaluator
    {
        public Task<Result<bool>> HasPermissionAsync(Guid userId, BuildingBlocks.Domain.Tenants.TenantPermission permission,
            Tenants.Application.Rbac.Models.PermissionContext? context = null, CancellationToken cancellationToken = default) => Task.FromResult(Result<bool>.Success(true));
        public IReadOnlySet<BuildingBlocks.Domain.Tenants.TenantPermission> GetPermissionsForRole(BuildingBlocks.Domain.Tenants.TenantRole role) => new HashSet<BuildingBlocks.Domain.Tenants.TenantPermission>();
        public Task<Result<IReadOnlySet<BuildingBlocks.Domain.Tenants.TenantPermission>>> GetPermissionsForUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<IReadOnlySet<BuildingBlocks.Domain.Tenants.TenantPermission>>.Success(new HashSet<BuildingBlocks.Domain.Tenants.TenantPermission>()));
    }
    private sealed class TestPortfolio(IWorkspaceRepository workspaces) : Tenants.Application.Squads.Services.IUserPortfolioService
    {
        public Task<Result<bool>> HasAccessToWorkspaceAsync(Guid userId, Guid workspaceId, CancellationToken cancellationToken = default) => Task.FromResult(Result<bool>.Success(true));
        public async Task<Result<IReadOnlyList<Guid>>> GetAccessibleWorkspaceIdsAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Result<IReadOnlyList<Guid>>.Success((await workspaces.GetAllAsync(cancellationToken: cancellationToken)).Select(w => w.Id).ToArray());
    }

    private sealed class FakeWorkspaceRepository : IWorkspaceRepository
    {
        public List<Workspace> Items { get; } = new();

        public Task<Workspace?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Items.FirstOrDefault(w => w.Id == id));
        }

        public Task<IReadOnlyList<Workspace>> GetAllAsync(bool? activeOnly = null, CancellationToken cancellationToken = default)
        {
            var query = Items.AsEnumerable();
            if (activeOnly.HasValue)
            {
                query = query.Where(w => w.IsActive == activeOnly.Value);
            }
            return Task.FromResult<IReadOnlyList<Workspace>>(query.ToList());
        }

        public Task<bool> ExistsByCnpjOrCpfAsync(string cnpjOrCpf, Guid? excludeId = null, CancellationToken cancellationToken = default)
        {
            var exists = Items.Any(w => w.CnpjOrCpf == cnpjOrCpf && (!excludeId.HasValue || w.Id != excludeId.Value));
            return Task.FromResult(exists);
        }

        public Task<int> CountActiveAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Items.Count(w => w.IsActive));
        }

        public Task AddAsync(Workspace workspace, CancellationToken cancellationToken = default)
        {
            Items.Add(workspace);
            return Task.CompletedTask;
        }

        public void Update(Workspace workspace)
        {
            var idx = Items.FindIndex(w => w.Id == workspace.Id);
            if (idx >= 0)
            {
                Items[idx] = workspace;
            }
        }
    }

    private sealed class FakeTenantUnitOfWork : ITenantUnitOfWork
    {
        public Task<int> CommitAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }

    private sealed class FakeTenantRepository : ITenantRepository
    {
        private readonly Tenant _tenant = Tenant.Create("Agência Teste", "11222333000181", "agencia-teste", SubscriptionTier.Starter).Value;

        public Task AddAsync(Tenant entity, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Update(Tenant entity) { }
        public void Remove(Tenant entity) { }
        public Task<Tenant?> GetByIdAsync(TenantId id, CancellationToken cancellationToken = default) => Task.FromResult<Tenant?>(_tenant);
        public Task<Tenant?> GetBySubdomainAsync(string subdomain, CancellationToken cancellationToken = default) => Task.FromResult<Tenant?>(_tenant);
        public Task<Tenant?> GetByCustomDomainAsync(string customDomain, CancellationToken cancellationToken = default) => Task.FromResult<Tenant?>(null);
        public Task<Tenant?> GetByCnpjAsync(string cnpj, CancellationToken cancellationToken = default) => Task.FromResult<Tenant?>(_tenant);
        public Task<IReadOnlyList<Tenant>> GetTenantsForDunningEvaluationAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Tenant>>(Array.Empty<Tenant>());
        public Task<IReadOnlyList<Tenant>> GetTenantsForTrialNoticeEvaluationAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Tenant>>(Array.Empty<Tenant>());
    }

    private sealed class FakePlanRepository : IPlanRepository
    {
        private readonly SubscriptionPlan _plan;

        public FakePlanRepository(int maxWorkspaces)
        {
            _plan = SubscriptionPlan.Create(
                "Starter",
                "Plano de teste",
                SubscriptionTier.Starter,
                99m,
                0,
                PlanLimits.Create(3, maxWorkspaces, 50_000m).Value,
                PlanFeatures.Create(false, false, false, false).Value).Value;
        }

        public Task AddAsync(SubscriptionPlan entity, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Update(SubscriptionPlan entity) { }
        public void Remove(SubscriptionPlan entity) { }
        public Task<SubscriptionPlan?> GetByIdAsync(PlanId id, CancellationToken cancellationToken = default) => Task.FromResult<SubscriptionPlan?>(_plan);
        public Task<bool> ExistsByNameAsync(string name, PlanId? excludePlanId = null, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<SubscriptionPlan?> GetByTierAsync(SubscriptionTier tier, CancellationToken cancellationToken = default) => Task.FromResult<SubscriptionPlan?>(_plan);
    }

    private sealed class WorkspaceResultEnvelope<T>
    {
        public bool IsSuccess { get; set; }
        public bool IsFailure { get; set; }
        public T Value { get; set; } = default!;
    }
}
