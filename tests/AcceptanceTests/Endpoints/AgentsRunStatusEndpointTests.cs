using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Application.Runs.DTOs;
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
/// Testes de aceitação para GET /api/v1/agents/runs/{runId} (Subfase 3.3).
/// </summary>
public sealed class AgentsRunStatusEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private static readonly Guid TestTenantId = Guid.NewGuid();
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private const string JwtTestKey = "agents-run-status-test-jwt-key-min-32-chars";
    private const string InputHash = "abc123";

    /// <summary>
    /// Inicializa a suíte com a fábrica Web.
    /// </summary>
    /// <param name="factory">Fábrica de aplicação.</param>
    public AgentsRunStatusEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Sem autenticação o GET retorna 401.
    /// </summary>
    [Fact]
    public async Task GetRun_WithoutAuthentication_ShouldReturnUnauthorized()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync($"/api/v1/agents/runs/{Guid.NewGuid()}?workspaceId={Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentRunDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Auth.Unauthorized");
    }

    /// <summary>
    /// Sem agents.read o GET retorna 403.
    /// </summary>
    [Fact]
    public async Task GetRun_WithoutPermission_ShouldReturnForbidden()
    {
        var client = CreateHost(allowRead: false, seed: RunSeed.None, Guid.NewGuid()).Client;
        var response = await client.GetAsync($"/api/v1/agents/runs/{Guid.NewGuid()}?workspaceId={Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentRunDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Auth.Forbidden");
    }

    /// <summary>
    /// Workspace vazio retorna 400 Agents.WorkspaceRequired.
    /// </summary>
    [Fact]
    public async Task GetRun_WhenWorkspaceEmpty_ShouldReturnBadRequest()
    {
        var client = CreateHost(allowRead: true, seed: RunSeed.None, Guid.NewGuid()).Client;
        var response = await client.GetAsync($"/api/v1/agents/runs/{Guid.NewGuid()}?workspaceId={Guid.Empty}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentRunDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
    }

    /// <summary>
    /// RunId vazio retorna 400.
    /// </summary>
    [Fact]
    public async Task GetRun_WhenRunIdEmpty_ShouldReturnBadRequest()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateHost(allowRead: true, seed: RunSeed.None, workspaceId).Client;
        var response = await client.GetAsync($"/api/v1/agents/runs/{Guid.Empty}?workspaceId={workspaceId}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>
    /// Corrida inexistente retorna 404 Agents.RunNotFound.
    /// </summary>
    [Fact]
    public async Task GetRun_WhenMissing_ShouldReturnNotFound()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateHost(allowRead: true, seed: RunSeed.None, workspaceId).Client;
        var response = await client.GetAsync($"/api/v1/agents/runs/{Guid.NewGuid()}?workspaceId={workspaceId}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentRunDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.RunNotFound.Code);
    }

    /// <summary>
    /// Corrida de outro workspace retorna 404 Agents.RunNotFound.
    /// </summary>
    [Fact]
    public async Task GetRun_WhenWorkspaceMismatch_ShouldReturnNotFound()
    {
        var workspaceId = Guid.NewGuid();
        var host = CreateHost(allowRead: true, seed: RunSeed.Queued, Guid.NewGuid());
        var response = await host.Client.GetAsync($"/api/v1/agents/runs/{host.RunId}?workspaceId={workspaceId}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentRunDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.RunNotFound.Code);
    }

    /// <summary>
    /// Corrida enfileirada devolve 200 sem proposta e sem payload.
    /// </summary>
    [Fact]
    public async Task GetRun_WhenQueued_ShouldReturnOkWithoutProposal()
    {
        var workspaceId = Guid.NewGuid();
        var host = CreateHost(allowRead: true, seed: RunSeed.Queued, workspaceId);
        var response = await host.Client.GetAsync($"/api/v1/agents/runs/{host.RunId}?workspaceId={workspaceId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync();
        json.Should().NotContain("payloadJson");
        json.Should().NotContain("prompt");
        var envelope = JsonSerializer.Deserialize<Result<AgentRunDto>>(json, JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.RunId.Should().Be(host.RunId);
        envelope.Value.WorkspaceId.Should().Be(workspaceId);
        envelope.Value.Status.Should().Be(AgentRunStatus.Queued);
        envelope.Value.Attempt.Should().Be(1);
        envelope.Value.InputHash.Should().Be(InputHash);
        envelope.Value.ProposalId.Should().BeNull();
        envelope.Value.FailureCode.Should().BeNull();
    }

    /// <summary>
    /// Corrida bem-sucedida devolve 200 com proposalId e sem JSON da proposta.
    /// </summary>
    [Fact]
    public async Task GetRun_WhenSucceeded_ShouldReturnProposalIdWithoutPayload()
    {
        var workspaceId = Guid.NewGuid();
        var host = CreateHost(allowRead: true, seed: RunSeed.Succeeded, workspaceId);
        var response = await host.Client.GetAsync($"/api/v1/agents/runs/{host.RunId}?workspaceId={workspaceId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync();
        json.Should().NotContain("agents.fake.v1");
        json.Should().NotContain("payloadJson");
        var envelope = JsonSerializer.Deserialize<Result<AgentRunDto>>(json, JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.Status.Should().Be(AgentRunStatus.Succeeded);
        envelope.Value.ProposalId.Should().Be(host.ProposalId);
        envelope.Value.FailureCode.Should().BeNull();
    }

    /// <summary>
    /// Corrida falha devolve 200 com o código estável.
    /// </summary>
    [Fact]
    public async Task GetRun_WhenFailed_ShouldReturnFailureCode()
    {
        var workspaceId = Guid.NewGuid();
        var host = CreateHost(allowRead: true, seed: RunSeed.Failed, workspaceId);
        var response = await host.Client.GetAsync($"/api/v1/agents/runs/{host.RunId}?workspaceId={workspaceId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentRunDto>>(JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.Status.Should().Be(AgentRunStatus.Failed);
        envelope.Value.FailureCode.Should().Be(AgentsErrors.ProposalInvalid.Code);
        envelope.Value.ProposalId.Should().BeNull();
    }

    /// <summary>
    /// O GET declara EndpointSummary e os status HTTP do contrato.
    /// </summary>
    [Fact]
    public void GetRun_ShouldDeclareOpenApiAttributes()
    {
        var method = typeof(AgentsController).GetMethod(nameof(AgentsController.GetRun));
        method.Should().NotBeNull();
        method!.GetCustomAttributes<EndpointSummaryAttribute>().Should().NotBeEmpty();
        var produces = method.GetCustomAttributes<ProducesResponseTypeAttribute>().ToList();
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status200OK);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status400BadRequest);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status401Unauthorized);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status403Forbidden);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status404NotFound);
    }

    private RunHost CreateHost(bool allowRead, RunSeed seed, Guid workspaceId)
    {
        var runs = new InMemoryAgentRunRepository();
        var proposals = new InMemoryAgentProposalRepository();
        Guid runId = Guid.Empty;
        Guid? proposalId = null;

        if (seed != RunSeed.None)
        {
            var key = AgentRunIdempotencyKey.Create(workspaceId, AgentKind.Seo, InputHash).Value;
            var run = AgentRun.Queue(workspaceId, AgentKind.Seo, key, Guid.NewGuid()).Value;
            if (seed is RunSeed.Succeeded or RunSeed.Failed)
            {
                run.MarkRunning().IsSuccess.Should().BeTrue();
            }

            if (seed == RunSeed.Succeeded)
            {
                run.Complete().IsSuccess.Should().BeTrue();
                var proposal = AgentProposal.Create(workspaceId, AgentKind.Seo, run.Id, """{"schema":"agents.fake.v1"}""").Value;
                proposals.AddAsync(proposal, CancellationToken.None).GetAwaiter().GetResult();
                proposalId = proposal.Id;
            }

            if (seed == RunSeed.Failed)
            {
                run.Fail(AgentsErrors.ProposalInvalid).IsSuccess.Should().BeTrue();
            }

            runId = run.Id;
            runs.AddAsync(run, CancellationToken.None).GetAwaiter().GetResult();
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
                services.AddSingleton(runs);
                services.AddSingleton(proposals);
                services.AddScoped<IAgentRunRepository>(_ => runs);
                services.AddScoped<IAgentProposalRepository>(_ => proposals);
            });
        }).CreateClient();

        client.DefaultRequestHeaders.Add("X-Tenant-Id", TestTenantId.ToString());
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateJwt());
        return new RunHost(client, runId, proposalId);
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

    private enum RunSeed
    {
        None,
        Queued,
        Succeeded,
        Failed,
    }

    private sealed record RunHost(HttpClient Client, Guid RunId, Guid? ProposalId);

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

    private sealed class InMemoryAgentRunRepository : IAgentRunRepository
    {
        private readonly List<AgentRun> _items = [];

        public Task<AgentRun?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.FirstOrDefault(run => run.Id == id));
        }

        public Task<AgentRun?> GetLatestByIdempotencyKeyAsync(
            Guid workspaceId,
            AgentKind kind,
            string idempotencyKey,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items
                .Where(run => run.WorkspaceId == workspaceId && run.Kind == kind && run.IdempotencyKey == idempotencyKey)
                .OrderByDescending(run => run.Attempt)
                .FirstOrDefault());
        }

        public Task AddAsync(AgentRun run, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _items.Add(run);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(AgentRun run, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<int> CountByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.Count(run => run.WorkspaceId == workspaceId));
        }

        public Task<IReadOnlyList<AgentRun>> ListByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AgentRun> listed = _items.Where(run => run.WorkspaceId == workspaceId).ToList();
            return Task.FromResult(listed);
        }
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
