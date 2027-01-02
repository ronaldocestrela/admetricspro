using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Application.Paid.DTOs;
using Agents.Domain.Paid;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using WebApi.Controllers.v1;
using Xunit;

namespace AcceptanceTests.Endpoints;

/// <summary>
/// Testes de aceitação para PUT e GET /api/v1/agents/paid-policy/{workspaceId}.
/// </summary>
public sealed class AgentsPaidPolicyEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private static readonly Guid TestTenantId = Guid.NewGuid();
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private const string JwtTestKey = "agents-paid-policy-test-jwt-key-min-32-chars";

    /// <summary>
    /// Inicializa a suíte com a fábrica Web.
    /// </summary>
    /// <param name="factory">Fábrica de aplicação.</param>
    public AgentsPaidPolicyEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Sem autenticação o PUT retorna 401.
    /// </summary>
    [Fact]
    public async Task UpsertPaidPolicy_WithoutAuthentication_ShouldReturnUnauthorized()
    {
        var client = _factory.CreateClient();
        var response = await client.PutAsync(
            $"/api/v1/agents/paid-policy/{Guid.NewGuid()}",
            JsonContent(new UpsertPaidAutonomyPolicyRequest("RecommendOnly", 50m)));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>
    /// Sem linha, o GET devolve o padrão RecommendOnly.
    /// </summary>
    [Fact]
    public async Task GetPaidPolicy_WhenMissing_ShouldReturnDefaultRecommendOnly()
    {
        var client = CreateClient(allowRead: true, allowWrite: false);
        var workspaceId = Guid.NewGuid();

        var response = await client.GetAsync($"/api/v1/agents/paid-policy/{workspaceId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = (await response.Content.ReadFromJsonAsync<Result<PaidAutonomyPolicyDto>>(JsonOptions))!;
        envelope.IsSuccess.Should().BeTrue();
        envelope.Value.Mode.Should().Be(PaidAutonomyMode.RecommendOnly);
        envelope.Value.BudgetFloorPercent.Should().Be(50m);
    }

    /// <summary>
    /// PUT com escrita grava o modo e o GET relê.
    /// </summary>
    [Fact]
    public async Task UpsertPaidPolicy_ThenGet_ShouldRoundTrip()
    {
        var client = CreateClient(allowRead: true, allowWrite: true);
        var workspaceId = Guid.NewGuid();

        var put = await client.PutAsync(
            $"/api/v1/agents/paid-policy/{workspaceId}",
            JsonContent(new UpsertPaidAutonomyPolicyRequest("PauseAndBudgetDown", 40m)));
        put.StatusCode.Should().Be(HttpStatusCode.OK);

        var get = await client.GetAsync($"/api/v1/agents/paid-policy/{workspaceId}");
        get.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = (await get.Content.ReadFromJsonAsync<Result<PaidAutonomyPolicyDto>>(JsonOptions))!;
        envelope.Value.Mode.Should().Be(PaidAutonomyMode.PauseAndBudgetDown);
        envelope.Value.BudgetFloorPercent.Should().Be(40m);
    }

    /// <summary>
    /// Quem só decide proposta não grava a política.
    /// </summary>
    [Fact]
    public async Task UpsertPaidPolicy_WhenOnlyProposalDecide_ShouldReturnForbidden()
    {
        var client = CreateClient(allowRead: true, allowWrite: false, allowDecide: true);
        var response = await client.PutAsync(
            $"/api/v1/agents/paid-policy/{Guid.NewGuid()}",
            JsonContent(new UpsertPaidAutonomyPolicyRequest("PauseAndBudgetDown", 50m)));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var envelope = (await response.Content.ReadFromJsonAsync<Result<PaidAutonomyPolicyDto>>(JsonOptions))!;
        envelope.Error.Code.Should().Be("Auth.Forbidden");
    }

    /// <summary>
    /// PUT e GET declaram EndpointSummary e ProducesResponseType 200 e 400.
    /// </summary>
    [Fact]
    public void PaidPolicyActions_ShouldDeclareOpenApiAttributes()
    {
        AssertOpenApi(typeof(AgentsController).GetMethod(nameof(AgentsController.UpsertPaidPolicy)));
        AssertOpenApi(typeof(AgentsController).GetMethod(nameof(AgentsController.GetPaidPolicy)));
    }

    private static void AssertOpenApi(MethodInfo? method)
    {
        method.Should().NotBeNull();
        method!.GetCustomAttributes<EndpointSummaryAttribute>().Should().NotBeEmpty();
        var produces = method.GetCustomAttributes<ProducesResponseTypeAttribute>().ToList();
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status200OK);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status400BadRequest);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status403Forbidden);
    }

    private HttpClient CreateClient(bool allowRead, bool allowWrite, bool allowDecide = false)
    {
        var policies = new InMemoryPaidAutonomyPolicyRepository();
        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["TenantJwt:SecretKey"] = JwtTestKey }));
            builder.ConfigureServices(services =>
            {
                services.AddScoped<Tenants.Application.Rbac.Services.IPermissionEvaluator>(_ =>
                    new TestPermissionEvaluator(allowRead, allowWrite, allowDecide));
                services.AddScoped<Tenants.Application.Squads.Services.IUserPortfolioService>(sp => ActivatorUtilities.CreateInstance<TestPortfolio>(sp));
                services.AddSingleton(policies);
                services.AddScoped<IPaidAutonomyPolicyRepository>(_ => policies);
                services.AddScoped<IAgentsUnitOfWork>(_ => new NoOpAgentsUnitOfWork());
            });
        }).CreateClient();

        client.DefaultRequestHeaders.Add("X-Tenant-Id", TestTenantId.ToString());
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateJwt());
        return client;
    }

    private static StringContent JsonContent(UpsertPaidAutonomyPolicyRequest request) =>
        new(JsonSerializer.Serialize(request), Encoding.UTF8, "application/json");

    private static string CreateJwt() => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
        issuer: "AdMetricsPro.Tenants",
        audience: "AdMetricsPro.ClientApp",
        claims:
        [
            new Claim("sub", Guid.NewGuid().ToString()),
            new Claim("tenant_id", TestTenantId.ToString())
        ],
        expires: DateTime.UtcNow.AddMinutes(10),
        signingCredentials: new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(JwtTestKey)),
            SecurityAlgorithms.HmacSha256)));

    private sealed class TestPermissionEvaluator(bool allowRead, bool allowWrite, bool allowDecide)
        : Tenants.Application.Rbac.Services.IPermissionEvaluator
    {
        public Task<Result<bool>> HasPermissionAsync(
            Guid userId,
            TenantPermission permission,
            Tenants.Application.Rbac.Models.PermissionContext? context = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<bool>.Success(
                (permission == TenantPermission.AgentsRead && allowRead)
                || (permission == TenantPermission.AgentsPaidPolicyWrite && allowWrite)
                || (permission == TenantPermission.AgentsProposalDecide && allowDecide)));

        public IReadOnlySet<TenantPermission> GetPermissionsForRole(TenantRole role) =>
            new HashSet<TenantPermission>();

        public Task<Result<IReadOnlySet<TenantPermission>>> GetPermissionsForUserAsync(
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<IReadOnlySet<TenantPermission>>.Success(new HashSet<TenantPermission>()));
    }

    private sealed class TestPortfolio : Tenants.Application.Squads.Services.IUserPortfolioService
    {
        public Task<Result<bool>> HasAccessToWorkspaceAsync(Guid userId, Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<bool>.Success(true));

        public Task<Result<IReadOnlyList<Guid>>> GetAccessibleWorkspaceIdsAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<IReadOnlyList<Guid>>.Success(Array.Empty<Guid>()));
    }

    private sealed class NoOpAgentsUnitOfWork : IAgentsUnitOfWork
    {
        public Task<int> CommitAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);
    }

    private sealed class InMemoryPaidAutonomyPolicyRepository : IPaidAutonomyPolicyRepository
    {
        private readonly List<PaidAutonomyPolicy> _items = [];

        public Task<PaidAutonomyPolicy?> GetByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.FirstOrDefault(item => item.WorkspaceId == workspaceId));
        }

        public Task AddAsync(PaidAutonomyPolicy policy, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _items.Add(policy);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(PaidAutonomyPolicy policy, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }
}
