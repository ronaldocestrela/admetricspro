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
using WebApi.ProposalAudit;
using WebApi.Controllers.v1;
using Xunit;

namespace AcceptanceTests.Endpoints;

/// <summary>
/// Testes de aceitação para POST /api/v1/agents/proposals/{id}:approve e :reject (Subfase 4.2).
/// </summary>
public sealed class AgentsProposalDecisionEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private static readonly Guid TestTenantId = Guid.NewGuid();
    private static readonly Guid TestUserId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private const string JwtTestKey = "agents-proposal-decide-jwt-key-min-32-chars!!";

    /// <summary>
    /// Inicializa a suíte com a fábrica Web.
    /// </summary>
    /// <param name="factory">Fábrica de aplicação.</param>
    public AgentsProposalDecisionEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Sem autenticação o POST retorna 401.
    /// </summary>
    [Fact]
    public async Task Approve_WithoutAuthentication_ShouldReturnUnauthorized()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsync(
            $"/api/v1/agents/proposals/{Guid.NewGuid()}:approve?workspaceId={Guid.NewGuid()}",
            JsonContent(new { comment = "segue" }));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>
    /// Sem agents.proposal.decide o POST retorna 403.
    /// </summary>
    [Fact]
    public async Task Approve_WithoutPermission_ShouldReturnForbidden()
    {
        var host = CreateHost(allowDecide: false, seedPending: true);
        var response = await host.Client.PostAsync(
            ApproveUrl(host.ProposalId, host.WorkspaceId),
            JsonContent(new { comment = "segue" }));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentProposalDecisionDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Auth.Forbidden");
    }

    /// <summary>
    /// Workspace vazio retorna 400 Agents.WorkspaceRequired.
    /// </summary>
    [Fact]
    public async Task Approve_WhenWorkspaceEmpty_ShouldReturnBadRequest()
    {
        var host = CreateHost(allowDecide: true, seedPending: true);
        var response = await host.Client.PostAsync(
            $"/api/v1/agents/proposals/{host.ProposalId}:approve?workspaceId={Guid.Empty}",
            JsonContent(new { comment = "segue" }));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentProposalDecisionDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
    }

    /// <summary>
    /// Recusar sem comentário retorna 400 Agents.RejectCommentRequired.
    /// </summary>
    [Fact]
    public async Task Reject_WithoutComment_ShouldReturnBadRequest()
    {
        var host = CreateHost(allowDecide: true, seedPending: true);
        var response = await host.Client.PostAsync(
            RejectUrl(host.ProposalId, host.WorkspaceId),
            JsonContent(new { comment = "" }));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentProposalDecisionDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.RejectCommentRequired.Code);
        host.Proposal!.Status.Should().Be(ProposalStatus.PendingApproval);
    }

    /// <summary>
    /// Proposta inexistente retorna 404 Agents.ProposalNotFound.
    /// </summary>
    [Fact]
    public async Task Approve_WhenMissing_ShouldReturnNotFound()
    {
        var host = CreateHost(allowDecide: true, seedPending: false);
        var response = await host.Client.PostAsync(
            ApproveUrl(Guid.NewGuid(), host.WorkspaceId),
            JsonContent(new { comment = "segue" }));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentProposalDecisionDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.ProposalNotFound.Code);
    }

    /// <summary>
    /// Proposta já aprovada retorna 409 Agents.ProposalSuperseded.
    /// </summary>
    [Fact]
    public async Task Approve_WhenAlreadyApproved_ShouldReturnConflict()
    {
        var host = CreateHost(allowDecide: true, seedPending: true, alreadyApproved: true);
        var response = await host.Client.PostAsync(
            ApproveUrl(host.ProposalId, host.WorkspaceId),
            JsonContent(new { comment = "de novo" }));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentProposalDecisionDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.ProposalSuperseded.Code);
    }

    /// <summary>
    /// Aprovar pendente devolve 200 com a decisão, sem payload JSON.
    /// </summary>
    [Fact]
    public async Task Approve_WhenPending_ShouldReturnApprovedDecision()
    {
        var host = CreateHost(allowDecide: true, seedPending: true);
        var response = await host.Client.PostAsync(
            ApproveUrl(host.ProposalId, host.WorkspaceId),
            JsonContent(new { comment = "pode seguir" }));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentProposalDecisionDto>>(JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.ProposalId.Should().Be(host.ProposalId);
        envelope.Value.WorkspaceId.Should().Be(host.WorkspaceId);
        envelope.Value.Status.Should().Be(ProposalStatus.Approved);
        envelope.Value.DecidedByUserId.Should().Be(TestUserId);
        envelope.Value.Comment.Should().Be("pode seguir");
        envelope.Value.AgentKind.Should().Be(AgentKind.Seo);
        host.Proposal!.Status.Should().Be(ProposalStatus.Approved);
    }

    /// <summary>
    /// Recusar pendente com comentário devolve 200 Rejected.
    /// </summary>
    [Fact]
    public async Task Reject_WhenPending_ShouldReturnRejectedDecision()
    {
        var host = CreateHost(allowDecide: true, seedPending: true);
        var response = await host.Client.PostAsync(
            RejectUrl(host.ProposalId, host.WorkspaceId),
            JsonContent(new { comment = "fora do briefing" }));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.Content.ReadFromJsonAsync<Result<AgentProposalDecisionDto>>(JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.Status.Should().Be(ProposalStatus.Rejected);
        envelope.Value.Comment.Should().Be("fora do briefing");
        host.Proposal!.Status.Should().Be(ProposalStatus.Rejected);
    }

    /// <summary>
    /// Aprovar uma pendente aposenta a Approved anterior do mesmo workspace e kind.
    /// </summary>
    [Fact]
    public async Task Approve_WhenPreviousApprovedExists_ShouldSupersedePrevious()
    {
        var workspaceId = Guid.NewGuid();
        var proposals = new InMemoryAgentProposalRepository();
        var previous = AgentProposal.Create(workspaceId, AgentKind.Seo, Guid.NewGuid(), """{"schema":"agents.fake.v1"}""").Value;
        previous.Approve(TestUserId, DateTime.UtcNow, "ok").IsSuccess.Should().BeTrue();
        var next = AgentProposal.Create(workspaceId, AgentKind.Seo, Guid.NewGuid(), """{"schema":"agents.fake.v1"}""").Value;
        await proposals.AddAsync(previous, CancellationToken.None);
        await proposals.AddAsync(next, CancellationToken.None);

        var client = CreateClient(allowDecide: true, proposals);
        var response = await client.PostAsync(
            ApproveUrl(next.Id, workspaceId),
            JsonContent(new { comment = "substitui" }));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        next.Status.Should().Be(ProposalStatus.Approved);
        previous.Status.Should().Be(ProposalStatus.Superseded);
        previous.Decision.Should().NotBeNull();
    }

    /// <summary>
    /// Approve e reject declaram EndpointSummary e os status HTTP do contrato.
    /// </summary>
    [Fact]
    public void DecisionActions_ShouldDeclareOpenApiAttributes()
    {
        AssertOpenApi(typeof(AgentsController).GetMethod(nameof(AgentsController.ApproveProposal)));
        AssertOpenApi(typeof(AgentsController).GetMethod(nameof(AgentsController.RejectProposal)));
    }

    private static void AssertOpenApi(MethodInfo? method)
    {
        method.Should().NotBeNull();
        method!.GetCustomAttributes<EndpointSummaryAttribute>().Should().NotBeEmpty();
        var produces = method.GetCustomAttributes<ProducesResponseTypeAttribute>().ToList();
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status200OK);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status400BadRequest);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status401Unauthorized);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status403Forbidden);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status404NotFound);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status409Conflict);
    }

    private static string ApproveUrl(Guid proposalId, Guid workspaceId) =>
        $"/api/v1/agents/proposals/{proposalId}:approve?workspaceId={workspaceId}";

    private static string RejectUrl(Guid proposalId, Guid workspaceId) =>
        $"/api/v1/agents/proposals/{proposalId}:reject?workspaceId={workspaceId}";

    private DecisionHost CreateHost(bool allowDecide, bool seedPending, bool alreadyApproved = false)
    {
        var workspaceId = Guid.NewGuid();
        var proposals = new InMemoryAgentProposalRepository();
        AgentProposal? proposal = null;
        if (seedPending)
        {
            proposal = AgentProposal.Create(workspaceId, AgentKind.Seo, Guid.NewGuid(), """{"schema":"agents.fake.v1"}""").Value;
            if (alreadyApproved)
            {
                proposal.Approve(TestUserId, DateTime.UtcNow, "ok").IsSuccess.Should().BeTrue();
            }

            proposals.AddAsync(proposal, CancellationToken.None).GetAwaiter().GetResult();
        }

        var client = CreateClient(allowDecide, proposals);
        return new DecisionHost(client, workspaceId, proposal?.Id ?? Guid.Empty, proposal);
    }

    private HttpClient CreateClient(bool allowDecide, InMemoryAgentProposalRepository proposals)
    {
        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["TenantJwt:SecretKey"] = JwtTestKey }));
            builder.ConfigureServices(services =>
            {
                services.AddScoped<Tenants.Application.Rbac.Services.IPermissionEvaluator>(_ =>
                    new TestPermissionEvaluator(allowDecide));
                services.AddScoped<Tenants.Application.Squads.Services.IUserPortfolioService>(sp => ActivatorUtilities.CreateInstance<TestPortfolio>(sp));
                services.AddSingleton(proposals);
                services.AddScoped<IAgentProposalRepository>(_ => proposals);
                services.AddScoped<IAgentsUnitOfWork>(sp => ActivatorUtilities.CreateInstance<NoOpAgentsUnitOfWork>(sp));
                services.AddScoped<IAgentsProposalDecisionAudit>(sp => ActivatorUtilities.CreateInstance<NoOpDecisionAudit>(sp));
            });
        }).CreateClient();

        client.DefaultRequestHeaders.Add("X-Tenant-Id", TestTenantId.ToString());
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateJwt());
        return client;
    }

    private static StringContent JsonContent(object body) =>
        new(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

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

    private sealed record DecisionHost(HttpClient Client, Guid WorkspaceId, Guid ProposalId, AgentProposal? Proposal);

    private sealed class TestPermissionEvaluator(bool allowDecide) : Tenants.Application.Rbac.Services.IPermissionEvaluator
    {
        public Task<Result<bool>> HasPermissionAsync(
            Guid userId,
            TenantPermission permission,
            Tenants.Application.Rbac.Models.PermissionContext? context = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<bool>.Success(permission == TenantPermission.AgentsProposalDecide && allowDecide));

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
        public Task<int> CommitAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }

    private sealed class NoOpDecisionAudit : IAgentsProposalDecisionAudit
    {
        public Task RecordAsync(
            AgentProposalDecisionDto decision,
            string? ipAddress,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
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

        public Task UpdateAsync(AgentProposal proposal, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<int> CountByWorkspaceAndStatusAsync(
            Guid workspaceId,
            ProposalStatus status,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.Count(proposal => proposal.WorkspaceId == workspaceId && proposal.Status == status));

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
