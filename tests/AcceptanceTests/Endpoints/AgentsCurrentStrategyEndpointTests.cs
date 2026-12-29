using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Contracts.Strategy;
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
/// Testes de aceitação para GET /api/v1/agents/strategy/current (roadmap 01, fase 6).
/// </summary>
public sealed class AgentsCurrentStrategyEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private static readonly Guid TestTenantId = Guid.NewGuid();
    private static readonly Guid TestUserId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private const string JwtTestKey = "agents-current-strategy-jwt-key-min-32ch";
    private const string ValidStrategyJson =
        """
        {
          "schema": "agents.strategy.v1",
          "positioning": "Consultoria próxima para agências que precisam de previsibilidade.",
          "offer": "Consultoria de tráfego pago",
          "icp": "Agências de médio porte no Brasil",
          "market": { "country": "Brasil", "city": "São Paulo" },
          "funnel": {
            "attract": { "action": "Publicar prova orgânica semanal" },
            "capture": { "action": "Oferecer diagnóstico na página" },
            "convert": { "action": "Agendar conversa comercial" }
          },
          "channelMix": [
            { "channel": "OrganicInstagram", "role": "Organic", "connected": true, "active": true },
            { "channel": "MetaAds", "role": "Paid", "connected": true, "active": true, "paidSharePercent": 100 }
          ],
          "paidReserve": null,
          "messages": {
            "attract": "Mostre o método com prova e recorte de praça.",
            "capture": "Convide para o diagnóstico.",
            "convert": "Feche a conversa com o próximo passo."
          },
          "kpis": [
            { "name": "Leads", "baseline": null, "target": 40 },
            { "name": "CPA", "baseline": null, "target": 80 }
          ],
          "plan": {
            "d30": [ { "action": "Alinhar oferta e página", "owner": "Agency" } ],
            "d60": [ { "action": "Ligar a conta Meta", "owner": "Client" } ],
            "d90": [ { "action": "Revisar mix e hipóteses", "owner": "Agency" } ]
          },
          "hypotheses": [
            { "statement": "Criativo de prova reduz CPA", "channel": "MetaAds", "stopCriterion": "CPA acima de 120 por 7 dias" }
          ],
          "gaps": [ "brandVoice" ],
          "input": {
            "dossierId": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910",
            "dossierVersion": 1,
            "monthlyMediaBudget": 5000,
            "channels": [ "OrganicInstagram", "MetaAds" ],
            "offer": "Consultoria de tráfego pago",
            "icp": "Agências de médio porte no Brasil",
            "market": { "country": "Brasil", "city": "São Paulo" },
            "seoReportId": null,
            "geoReportId": null,
            "paidMetricsPresent": false,
            "socialMetricsPresent": false,
            "connectedChannels": [ "OrganicInstagram" ]
          },
          "forbiddenTermsSnapshot": [ "garantido", "milagre" ]
        }
        """;

    /// <summary>
    /// Inicializa a suíte com a fábrica Web.
    /// </summary>
    /// <param name="factory">Fábrica de aplicação.</param>
    public AgentsCurrentStrategyEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Sem autenticação o GET retorna 401.
    /// </summary>
    [Fact]
    public async Task GetCurrentStrategy_WithoutAuthentication_ShouldReturnUnauthorized()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync($"/api/v1/agents/strategy/current?workspaceId={Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var envelope = await response.Content.ReadFromJsonAsync<Result<CurrentStrategyDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Auth.Unauthorized");
    }

    /// <summary>
    /// Sem agents.read o GET retorna 403.
    /// </summary>
    [Fact]
    public async Task GetCurrentStrategy_WithoutPermission_ShouldReturnForbidden()
    {
        var host = CreateHost(allowRead: false, seedApproved: false);
        var response = await host.Client.GetAsync(CurrentUrl(host.WorkspaceId));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var envelope = await response.Content.ReadFromJsonAsync<Result<CurrentStrategyDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Auth.Forbidden");
    }

    /// <summary>
    /// Workspace vazio retorna 400 Agents.WorkspaceRequired.
    /// </summary>
    [Fact]
    public async Task GetCurrentStrategy_WhenWorkspaceEmpty_ShouldReturnBadRequest()
    {
        var host = CreateHost(allowRead: true, seedApproved: false);
        var response = await host.Client.GetAsync(CurrentUrl(Guid.Empty));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var envelope = await response.Content.ReadFromJsonAsync<Result<CurrentStrategyDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
    }

    /// <summary>
    /// Sem vigente o GET retorna 404 Agents.ProposalNotFound.
    /// </summary>
    [Fact]
    public async Task GetCurrentStrategy_WhenMissing_ShouldReturnNotFound()
    {
        var host = CreateHost(allowRead: true, seedApproved: false);
        var response = await host.Client.GetAsync(CurrentUrl(host.WorkspaceId));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var envelope = await response.Content.ReadFromJsonAsync<Result<CurrentStrategyDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.ProposalNotFound.Code);
    }

    /// <summary>
    /// Com vigente o GET devolve o DTO tipado da estratégia.
    /// </summary>
    [Fact]
    public async Task GetCurrentStrategy_WhenApproved_ShouldReturnTypedDto()
    {
        var host = CreateHost(allowRead: true, seedApproved: true);
        var response = await host.Client.GetAsync(CurrentUrl(host.WorkspaceId));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.Content.ReadFromJsonAsync<Result<CurrentStrategyDto>>(JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.StrategyProposalId.Should().Be(host.ProposalId);
        envelope.Value.WorkspaceId.Should().Be(host.WorkspaceId);
        envelope.Value.Schema.Should().Be("agents.strategy.v1");
        envelope.Value.Offer.Should().Be("Consultoria de tráfego pago");
        envelope.Value.ChannelMix.Should().Contain(item => item.Channel == "MetaAds" && item.Role == "Paid");
        envelope.Value.Plan.D90.Should().NotBeEmpty();
    }

    /// <summary>
    /// GET strategy/current declara EndpointSummary e os status HTTP do contrato.
    /// </summary>
    [Fact]
    public void CurrentStrategyAction_ShouldDeclareOpenApiAttributes()
    {
        var method = typeof(AgentsController).GetMethod(nameof(AgentsController.GetCurrentStrategy));
        method.Should().NotBeNull();
        method!.GetCustomAttributes<EndpointSummaryAttribute>().Should().NotBeEmpty();
        var produces = method.GetCustomAttributes<ProducesResponseTypeAttribute>().ToList();
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status200OK);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status400BadRequest);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status401Unauthorized);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status403Forbidden);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status404NotFound);
    }

    private static string CurrentUrl(Guid workspaceId) =>
        $"/api/v1/agents/strategy/current?workspaceId={workspaceId}";

    private CurrentHost CreateHost(bool allowRead, bool seedApproved)
    {
        var workspaceId = Guid.NewGuid();
        var proposals = new InMemoryAgentProposalRepository();
        AgentProposal? proposal = null;
        if (seedApproved)
        {
            proposal = AgentProposal.Create(workspaceId, AgentKind.Strategist, Guid.NewGuid(), ValidStrategyJson).Value;
            proposal.Approve(TestUserId, DateTime.UtcNow, "ok").IsSuccess.Should().BeTrue();
            proposals.AddAsync(proposal, CancellationToken.None).GetAwaiter().GetResult();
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
        return new CurrentHost(client, workspaceId, proposal?.Id ?? Guid.Empty);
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

    private sealed record CurrentHost(HttpClient Client, Guid WorkspaceId, Guid ProposalId);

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
