using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Application.Handoffs.DTOs;
using Agents.Domain;
using Agents.Domain.Handoffs;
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
using WebApi.Controllers.v1;
using Xunit;

namespace AcceptanceTests.Endpoints;

/// <summary>
/// Testes de aceitação para GET /api/v1/agents/handoffs (Subfase 5.2).
/// </summary>
public sealed class AgentsHandoffsEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private static readonly Guid TestTenantId = Guid.NewGuid();
    private static readonly Guid TestUserId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private const string JwtTestKey = "agents-handoffs-endpoint-jwt-key-min-32ch";

    /// <summary>
    /// Inicializa a suíte com a fábrica Web.
    /// </summary>
    /// <param name="factory">Fábrica de aplicação.</param>
    public AgentsHandoffsEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Sem autenticação o GET retorna 401.
    /// </summary>
    [Fact]
    public async Task GetHandoffs_WithoutAuthentication_ShouldReturnUnauthorized()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync($"/api/v1/agents/handoffs?workspaceId={Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentHandoffsDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Auth.Unauthorized");
    }

    /// <summary>
    /// Sem agents.read o GET retorna 403.
    /// </summary>
    [Fact]
    public async Task GetHandoffs_WithoutPermission_ShouldReturnForbidden()
    {
        var host = CreateHost(allowRead: false, seedCurrent: false);
        var response = await host.Client.GetAsync(HandoffsUrl(host.WorkspaceId));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentHandoffsDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Auth.Forbidden");
    }

    /// <summary>
    /// Workspace vazio retorna 400 Agents.WorkspaceRequired.
    /// </summary>
    [Fact]
    public async Task GetHandoffs_WhenWorkspaceEmpty_ShouldReturnBadRequest()
    {
        var host = CreateHost(allowRead: true, seedCurrent: false);
        var response = await host.Client.GetAsync(HandoffsUrl(Guid.Empty));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentHandoffsDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
    }

    /// <summary>
    /// Sem handoff o GET devolve 200 com os cinco destinos bloqueados.
    /// </summary>
    [Fact]
    public async Task GetHandoffs_WhenEmpty_ShouldReturnBlockedDestinations()
    {
        var host = CreateHost(allowRead: true, seedCurrent: false);
        var response = await host.Client.GetAsync(HandoffsUrl(host.WorkspaceId));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentHandoffsDto>>(JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.WorkspaceId.Should().Be(host.WorkspaceId);
        envelope.Value.Eligible.Should().BeEmpty();
        envelope.Value.Stale.Should().BeEmpty();
        envelope.Value.Blocked.Select(item => item.DestinationKind).Should().Equal(
            AgentKind.SocialIdeation,
            AgentKind.PaidMeta,
            AgentKind.PaidGoogle,
            AgentKind.PaidTikTok,
            AgentKind.PaidBing);
        envelope.Value.Blocked.Should().OnlyContain(item => item.State == AgentHandoffUiState.Blocked);
    }

    /// <summary>
    /// Com handoffs vigentes o GET lista os destinos elegíveis.
    /// </summary>
    [Fact]
    public async Task GetHandoffs_WhenCurrent_ShouldReturnEligibleDestinations()
    {
        var host = CreateHost(allowRead: true, seedCurrent: true);
        var response = await host.Client.GetAsync(HandoffsUrl(host.WorkspaceId));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentHandoffsDto>>(JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.Eligible.Select(item => item.DestinationKind).Should().Equal(
            AgentKind.SocialIdeation,
            AgentKind.PaidMeta);
        envelope.Value.Eligible.Should().OnlyContain(item =>
            item.State == AgentHandoffUiState.Eligible
            && item.Status == HandoffStatus.Current
            && item.HandoffId != null);
        envelope.Value.Blocked.Select(item => item.DestinationKind).Should().Equal(
            AgentKind.PaidGoogle,
            AgentKind.PaidTikTok,
            AgentKind.PaidBing);
        envelope.Value.Stale.Should().BeEmpty();
    }

    /// <summary>
    /// GET handoffs declara EndpointSummary e os status HTTP do contrato.
    /// </summary>
    [Fact]
    public void HandoffsAction_ShouldDeclareOpenApiAttributes()
    {
        var method = typeof(AgentsController).GetMethod(nameof(AgentsController.GetHandoffs));
        method.Should().NotBeNull();
        method!.GetCustomAttributes<EndpointSummaryAttribute>().Should().NotBeEmpty();
        var produces = method.GetCustomAttributes<ProducesResponseTypeAttribute>().ToList();
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status200OK);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status400BadRequest);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status401Unauthorized);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status403Forbidden);
    }

    private static string HandoffsUrl(Guid workspaceId) =>
        $"/api/v1/agents/handoffs?workspaceId={workspaceId}";

    private HandoffsHost CreateHost(bool allowRead, bool seedCurrent)
    {
        var workspaceId = Guid.NewGuid();
        var handoffs = new InMemoryAgentHandoffRepository();
        if (seedCurrent)
        {
            var createdAtUtc = new DateTime(2026, 12, 21, 21, 0, 0, DateTimeKind.Utc);
            handoffs.AddAsync(
                AgentHandoff.Open(workspaceId, Guid.NewGuid(), AgentKind.Strategist, AgentKind.SocialIdeation, createdAtUtc).Value,
                CancellationToken.None).GetAwaiter().GetResult();
            handoffs.AddAsync(
                AgentHandoff.Open(workspaceId, Guid.NewGuid(), AgentKind.Strategist, AgentKind.PaidMeta, createdAtUtc).Value,
                CancellationToken.None).GetAwaiter().GetResult();
        }

        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["TenantJwt:SecretKey"] = JwtTestKey }));
            builder.ConfigureServices(services =>
            {
                services.AddScoped<Tenants.Application.Rbac.Services.IPermissionEvaluator>(_ =>
                    new TestPermissionEvaluator(allowRead));
                services.AddScoped<Tenants.Application.Squads.Services.IUserPortfolioService>(sp => ActivatorUtilities.CreateInstance<TestPortfolio>(sp));
                services.AddSingleton(handoffs);
                services.AddScoped<IAgentHandoffRepository>(_ => handoffs);
            });
        }).CreateClient();

        client.DefaultRequestHeaders.Add("X-Tenant-Id", TestTenantId.ToString());
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateJwt());
        return new HandoffsHost(client, workspaceId);
    }

    private static string CreateJwt() => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
        issuer: "AdMetricsPro.Tenants",
        audience: "AdMetricsPro.ClientApp",
        claims:
        [
            new Claim("sub", TestUserId.ToString()),
            new Claim("email", "gestor@agencia.test"),
            new Claim("tenant_id", TestTenantId.ToString())
        ],
        expires: DateTime.UtcNow.AddMinutes(10),
        signingCredentials: new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(JwtTestKey)),
            SecurityAlgorithms.HmacSha256)));

    private sealed record HandoffsHost(HttpClient Client, Guid WorkspaceId);

    private sealed class TestPermissionEvaluator(bool allowRead) : Tenants.Application.Rbac.Services.IPermissionEvaluator
    {
        public Task<Result<bool>> HasPermissionAsync(
            Guid userId,
            TenantPermission permission,
            Tenants.Application.Rbac.Models.PermissionContext? context = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<bool>.Success(permission == TenantPermission.AgentsRead && allowRead));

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

    private sealed class InMemoryAgentHandoffRepository : IAgentHandoffRepository
    {
        private readonly List<AgentHandoff> _items = [];

        public Task<AgentHandoff?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.FirstOrDefault(handoff => handoff.Id == id));
        }

        public Task<AgentHandoff?> GetCurrentByWorkspaceAndDestinationAsync(
            Guid workspaceId,
            AgentKind destinationKind,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.FirstOrDefault(handoff =>
                handoff.WorkspaceId == workspaceId
                && handoff.DestinationKind == destinationKind
                && handoff.Status == HandoffStatus.Current));
        }

        public Task<IReadOnlyList<AgentHandoff>> ListCurrentByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AgentHandoff> current = _items
                .Where(handoff => handoff.WorkspaceId == workspaceId && handoff.Status == HandoffStatus.Current)
                .ToList();
            return Task.FromResult(current);
        }

        public Task<IReadOnlyList<AgentHandoff>> ListByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AgentHandoff> listed = _items
                .Where(handoff => handoff.WorkspaceId == workspaceId)
                .ToList();
            return Task.FromResult(listed);
        }

        public Task AddAsync(AgentHandoff handoff, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _items.Add(handoff);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(AgentHandoff handoff, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
