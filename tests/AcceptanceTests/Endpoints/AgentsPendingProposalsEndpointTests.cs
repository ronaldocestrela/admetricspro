using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Application.Proposals.DTOs;
using Agents.Domain;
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
using WebApi.Controllers.v1;
using Xunit;

namespace AcceptanceTests.Endpoints;

/// <summary>
/// Testes de aceitação para GET /api/v1/agents/proposals (Subfase 7.1).
/// </summary>
public sealed class AgentsPendingProposalsEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private static readonly Guid TestTenantId = Guid.NewGuid();
    private static readonly Guid TestUserId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private const string JwtTestKey = "agents-pending-proposals-jwt-key-min-32";

    /// <summary>
    /// Inicializa a suíte com a fábrica Web.
    /// </summary>
    /// <param name="factory">Fábrica de aplicação.</param>
    public AgentsPendingProposalsEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Sem autenticação o GET retorna 401.
    /// </summary>
    [Fact]
    public async Task ListPending_WithoutAuthentication_ShouldReturnUnauthorized()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync($"/api/v1/agents/proposals?workspaceId={Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var envelope = await response.Content.ReadFromJsonAsync<Result<IReadOnlyList<PendingAgentProposalDto>>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Auth.Unauthorized");
    }

    /// <summary>
    /// Sem agents.read o GET retorna 403.
    /// </summary>
    [Fact]
    public async Task ListPending_WithoutPermission_ShouldReturnForbidden()
    {
        var host = CreateHost(allowRead: false, seed: false);
        var response = await host.Client.GetAsync(ListUrl(host.WorkspaceId));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var envelope = await response.Content.ReadFromJsonAsync<Result<IReadOnlyList<PendingAgentProposalDto>>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Auth.Forbidden");
    }

    /// <summary>
    /// Workspace vazio retorna 400 Agents.WorkspaceRequired.
    /// </summary>
    [Fact]
    public async Task ListPending_WhenWorkspaceEmpty_ShouldReturnBadRequest()
    {
        var host = CreateHost(allowRead: true, seed: false);
        var response = await host.Client.GetAsync(ListUrl(Guid.Empty));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var envelope = await response.Content.ReadFromJsonAsync<Result<IReadOnlyList<PendingAgentProposalDto>>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
    }

    /// <summary>
    /// Sem pendente o GET devolve 200 com lista vazia.
    /// </summary>
    [Fact]
    public async Task ListPending_WhenEmpty_ShouldReturnEmptyList()
    {
        var host = CreateHost(allowRead: true, seed: false);
        var response = await host.Client.GetAsync(ListUrl(host.WorkspaceId));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.Content.ReadFromJsonAsync<Result<IReadOnlyList<PendingAgentProposalDto>>>(JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.Should().BeEmpty();
    }

    /// <summary>
    /// Com pendentes o GET lista só PendingApproval, versão maior primeiro, com payload.
    /// </summary>
    [Fact]
    public async Task ListPending_WhenSeeded_ShouldReturnPendingWithPayload()
    {
        var host = CreateHost(allowRead: true, seed: true);
        var response = await host.Client.GetAsync(ListUrl(host.WorkspaceId));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.Content.ReadFromJsonAsync<Result<IReadOnlyList<PendingAgentProposalDto>>>(JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.Should().ContainSingle();
        envelope.Value[0].ProposalId.Should().Be(host.PendingId);
        envelope.Value[0].Status.Should().Be(ProposalStatus.PendingApproval);
        envelope.Value[0].PayloadJson.Should().Be("""{"schema":"agents.fake.v1"}""");
        envelope.Value[0].WorkspaceId.Should().Be(host.WorkspaceId);

        var json = await response.Content.ReadAsStringAsync();
        json.Should().NotContain("prompt");
        json.Should().Contain("payloadJson");
    }

    /// <summary>
    /// GET proposals declara EndpointSummary e os status HTTP do contrato.
    /// </summary>
    [Fact]
    public void ListPendingAction_ShouldDeclareOpenApiAttributes()
    {
        var method = typeof(AgentsController).GetMethod(nameof(AgentsController.ListPendingProposals));
        method.Should().NotBeNull();
        method!.GetCustomAttributes<EndpointSummaryAttribute>().Should().NotBeEmpty();
        var produces = method.GetCustomAttributes<ProducesResponseTypeAttribute>().ToList();
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status200OK);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status400BadRequest);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status401Unauthorized);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status403Forbidden);
    }

    private static string ListUrl(Guid workspaceId) =>
        $"/api/v1/agents/proposals?workspaceId={workspaceId}";

    private PendingHost CreateHost(bool allowRead, bool seed)
    {
        var workspaceId = Guid.NewGuid();
        var proposals = new InMemoryAgentProposalRepository();
        Guid pendingId = Guid.Empty;

        if (seed)
        {
            var pending = AgentProposal.Create(workspaceId, AgentKind.Seo, Guid.NewGuid(), """{"schema":"agents.fake.v1"}""").Value;
            var approved = AgentProposal.Create(workspaceId, AgentKind.Geo, Guid.NewGuid(), """{"ok":true}""").Value;
            approved.Approve(TestUserId, DateTime.UtcNow, null).IsSuccess.Should().BeTrue();
            proposals.AddAsync(pending, CancellationToken.None).GetAwaiter().GetResult();
            proposals.AddAsync(approved, CancellationToken.None).GetAwaiter().GetResult();
            pendingId = pending.Id;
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
                services.AddSingleton(proposals);
                services.AddScoped<IAgentProposalRepository>(_ => proposals);
            });
        }).CreateClient();

        client.DefaultRequestHeaders.Add("X-Tenant-Id", TestTenantId.ToString());
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateJwt());
        return new PendingHost(client, workspaceId, pendingId);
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

    private sealed record PendingHost(HttpClient Client, Guid WorkspaceId, Guid PendingId);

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

    private sealed class InMemoryAgentProposalRepository : IAgentProposalRepository
    {
        private readonly List<AgentProposal> _items = [];

        public Task<AgentProposal?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.FirstOrDefault(proposal => proposal.Id == id));
        }

        public Task<AgentProposal?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items
                .Where(proposal => proposal.RunId == runId)
                .OrderByDescending(proposal => proposal.Version)
                .FirstOrDefault());
        }

        public Task AddAsync(AgentProposal proposal, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _items.Add(proposal);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(AgentProposal proposal, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<int> CountByWorkspaceAndStatusAsync(
            Guid workspaceId,
            ProposalStatus status,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.Count(proposal => proposal.WorkspaceId == workspaceId && proposal.Status == status));
        }

        public Task<IReadOnlyList<AgentProposal>> ListApprovedByWorkspaceAndKindAsync(
            Guid workspaceId,
            AgentKind kind,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AgentProposal> approved = _items
                .Where(proposal =>
                    proposal.WorkspaceId == workspaceId
                    && proposal.Kind == kind
                    && proposal.Status == ProposalStatus.Approved)
                .ToList();
            return Task.FromResult(approved);
        }

        public Task<AgentProposal?> GetCurrentApprovedByWorkspaceAndKindAsync(
            Guid workspaceId,
            AgentKind kind,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = AgentProposal.SelectCurrentApproved(
                _items.Where(proposal => proposal.WorkspaceId == workspaceId && proposal.Kind == kind));
            return Task.FromResult(current.IsSuccess ? current.Value : null);
        }

        public Task<IReadOnlyList<AgentProposal>> ListPendingByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AgentProposal> pending = _items
                .Where(proposal => proposal.WorkspaceId == workspaceId && proposal.Status == ProposalStatus.PendingApproval)
                .ToList();
            return Task.FromResult(pending);
        }
    }
}
