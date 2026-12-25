using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Application.Status.DTOs;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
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
using System.Text;
using WebApi.Controllers.v1;
using Xunit;

namespace AcceptanceTests.Endpoints;

/// <summary>
/// Testes de aceitação para GET /api/v1/agents/status (Subfase 1.4).
/// </summary>
public sealed class AgentsStatusEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private static readonly Guid TestTenantId = Guid.NewGuid();
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private const string JwtTestKey = "agents-status-test-jwt-key-minimum-32-characters";

    /// <summary>
    /// Inicializa a suíte com a fábrica Web.
    /// </summary>
    /// <param name="factory">Fábrica de aplicação.</param>
    public AgentsStatusEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Sem autenticação retorna 401 com envelope Result.
    /// </summary>
    [Fact]
    public async Task GetStatus_WithoutAuthentication_ShouldReturnUnauthorized()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync($"/api/v1/agents/status?workspaceId={Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentsModuleStatusDto>>(JsonOptions);
        envelope.Should().NotBeNull();
        envelope!.IsFailure.Should().BeTrue();
        envelope.Error.Code.Should().Be("Auth.Unauthorized");
    }

    /// <summary>
    /// WorkspaceId vazio retorna 400 Agents.WorkspaceRequired.
    /// </summary>
    [Fact]
    public async Task GetStatus_WhenWorkspaceEmpty_ShouldReturnBadRequest()
    {
        var client = CreateClient(allowAllPermissions: true);

        var response = await client.GetAsync($"/api/v1/agents/status?workspaceId={Guid.Empty}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentsModuleStatusDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Agents.WorkspaceRequired");
    }

    /// <summary>
    /// Workspace válido sem linhas retorna 200 com contagens zeradas.
    /// </summary>
    [Fact]
    public async Task GetStatus_WhenWorkspaceExists_ShouldReturnOkWithZeroCounts()
    {
        var client = CreateClient(allowAllPermissions: true);

        var response = await client.GetAsync($"/api/v1/agents/status?workspaceId={Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentsModuleStatusDto>>(JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.Runs.Should().Be(0);
        envelope.Value.PendingApprovals.Should().Be(0);
    }

    /// <summary>
    /// Sem permissão AgentsRead retorna 403.
    /// </summary>
    [Fact]
    public async Task GetStatus_WhenForbidden_ShouldReturnForbidden()
    {
        var client = CreateClient(allowAllPermissions: false);

        var response = await client.GetAsync($"/api/v1/agents/status?workspaceId={Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentsModuleStatusDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Auth.Forbidden");
    }

    /// <summary>
    /// O método GET do AgentsController declara EndpointSummary e ProducesResponseType 200/400.
    /// </summary>
    [Fact]
    public void GetStatusAction_ShouldDeclareOpenApiAttributes()
    {
        var method = typeof(AgentsController).GetMethod(nameof(AgentsController.GetStatus));
        method.Should().NotBeNull();

        method!.GetCustomAttributes<EndpointSummaryAttribute>().Should().NotBeEmpty();
        var produces = method.GetCustomAttributes<ProducesResponseTypeAttribute>().ToList();
        produces.Should().Contain(p => p.StatusCode == StatusCodes.Status200OK);
        produces.Should().Contain(p => p.StatusCode == StatusCodes.Status400BadRequest);
    }

    private HttpClient CreateClient(bool allowAllPermissions)
    {
        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["TenantJwt:SecretKey"] = JwtTestKey }));
            builder.ConfigureServices(services =>
            {
                services.AddScoped<Tenants.Application.Rbac.Services.IPermissionEvaluator>(_ =>
                    new TestPermissionEvaluator(allowAllPermissions));
                services.AddScoped<Tenants.Application.Squads.Services.IUserPortfolioService>(sp => ActivatorUtilities.CreateInstance<TestPortfolio>(sp));
                services.AddScoped<IAgentRunRepository>(sp => ActivatorUtilities.CreateInstance<EmptyAgentRunRepository>(sp));
                services.AddScoped<IAgentProposalRepository>(sp => ActivatorUtilities.CreateInstance<EmptyAgentProposalRepository>(sp));
            });
        }).CreateClient();

        client.DefaultRequestHeaders.Add("X-Tenant-Id", TestTenantId.ToString());
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateJwt());
        return client;
    }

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

    private sealed class TestPermissionEvaluator(bool allow) : Tenants.Application.Rbac.Services.IPermissionEvaluator
    {
        public Task<Result<bool>> HasPermissionAsync(
            Guid userId,
            TenantPermission permission,
            Tenants.Application.Rbac.Models.PermissionContext? context = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<bool>.Success(allow && permission == TenantPermission.AgentsRead));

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

    private sealed class EmptyAgentRunRepository : IAgentRunRepository
    {
        public Task<AgentRun?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<AgentRun?>(null);

        public Task<AgentRun?> GetLatestByIdempotencyKeyAsync(
            Guid workspaceId,
            AgentKind kind,
            string idempotencyKey,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<AgentRun?>(null);

        public Task AddAsync(AgentRun run, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task UpdateAsync(AgentRun run, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<int> CountByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(0);

        public Task<IReadOnlyList<AgentRun>> ListByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgentRun>>([]);
    }

    private sealed class EmptyAgentProposalRepository : IAgentProposalRepository
    {
        public Task<AgentProposal?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<AgentProposal?>(null);

        public Task<AgentProposal?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default) =>
            Task.FromResult<AgentProposal?>(null);

        public Task AddAsync(AgentProposal proposal, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task UpdateAsync(AgentProposal proposal, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<int> CountByWorkspaceAndStatusAsync(
            Guid workspaceId,
            ProposalStatus status,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(0);

        public Task<IReadOnlyList<AgentProposal>> ListApprovedByWorkspaceAndKindAsync(
            Guid workspaceId,
            AgentKind kind,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgentProposal>>([]);

        public Task<AgentProposal?> GetCurrentApprovedByWorkspaceAndKindAsync(
            Guid workspaceId,
            AgentKind kind,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<AgentProposal?>(null);

        public Task<IReadOnlyList<AgentProposal>> ListPendingByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgentProposal>>([]);
    }
}
