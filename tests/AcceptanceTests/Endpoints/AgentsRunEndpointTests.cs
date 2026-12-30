using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Application.Messaging;
using Agents.Application.Runs;
using Agents.Application.Runs.DTOs;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Handoffs;
using Agents.Domain.Runs;
using Agents.Domain.Usage;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Tenants.Queries.GetTenantAgentUsageCeilings;
using BuildingBlocks.Domain.Messaging;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Domain.Tenants;
using Master.Application.Repositories;
using Master.Domain.Plans;
using Master.Domain.Tenants;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using WebApi.Controllers.v1;
using Xunit;

namespace AcceptanceTests.Endpoints;

/// <summary>
/// Testes de aceitação para POST /api/v1/agents/runs (Subfase 3.2.3).
/// </summary>
public sealed class AgentsRunEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private static readonly Guid TestTenantId = Guid.NewGuid();
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private const string JwtTestKey = "agents-run-test-jwt-key-minimum-32-characters!!";

    /// <summary>
    /// Inicializa a suíte com a fábrica Web.
    /// </summary>
    /// <param name="factory">Fábrica de aplicação.</param>
    public AgentsRunEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Sem autenticação o POST retorna 401.
    /// </summary>
    [Fact]
    public async Task EnqueueRun_WithoutAuthentication_ShouldReturnUnauthorized()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsync("/api/v1/agents/runs", JsonContent(ValidBody(Guid.NewGuid())));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var envelope = await response.Content.ReadFromJsonAsync<Result<EnqueueAgentRunDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Auth.Unauthorized");
    }

    /// <summary>
    /// Sem agents.runs.write o POST retorna 403.
    /// </summary>
    [Fact]
    public async Task EnqueueRun_WithoutPermission_ShouldReturnForbidden()
    {
        var client = CreateClient(allowWrite: false);
        var response = await client.PostAsync("/api/v1/agents/runs", JsonContent(ValidBody(Guid.NewGuid())));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    /// <summary>
    /// Workspace vazio retorna 400 Agents.WorkspaceRequired.
    /// </summary>
    [Fact]
    public async Task EnqueueRun_WhenWorkspaceEmpty_ShouldReturnBadRequest()
    {
        var client = CreateClient(allowWrite: true);
        var response = await client.PostAsync("/api/v1/agents/runs", JsonContent(ValidBody(Guid.Empty)));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var envelope = await response.Content.ReadFromJsonAsync<Result<EnqueueAgentRunDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
    }

    /// <summary>
    /// Sem dossiê vigente retorna 404 Agents.DossierNotFound.
    /// </summary>
    [Fact]
    public async Task EnqueueRun_WhenDossierMissing_ShouldReturnNotFound()
    {
        var client = CreateClient(allowWrite: true);
        var response = await client.PostAsync("/api/v1/agents/runs", JsonContent(ValidBody(Guid.NewGuid())));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var envelope = await response.Content.ReadFromJsonAsync<Result<EnqueueAgentRunDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.DossierNotFound.Code);
    }

    /// <summary>
    /// Corrida ativa da mesma chave retorna 409 Agents.RunInProgress.
    /// </summary>
    [Fact]
    public async Task EnqueueRun_WhenRunInProgress_ShouldReturnConflict()
    {
        var workspaceId = Guid.NewGuid();
        var host = CreateHost(allowWrite: true, seedDossier: true, seedActiveRun: true, workspaceId);
        var client = host.Client;
        var response = await client.PostAsync("/api/v1/agents/runs", JsonContent(ValidBody(workspaceId)));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var envelope = await response.Content.ReadFromJsonAsync<Result<EnqueueAgentRunDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Agents.RunInProgress");
        envelope.Error.Should().BeOfType<AgentRunInProgressError>().Which.RunId.Should().Be(host.ActiveRunId);
    }

    /// <summary>
    /// Com dossiê vigente o POST devolve 200 com runId e status Queued.
    /// </summary>
    [Fact]
    public async Task EnqueueRun_WhenDossierExists_ShouldReturnQueuedRun()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateHost(allowWrite: true, seedDossier: true, seedActiveRun: false, workspaceId).Client;
        var response = await client.PostAsync("/api/v1/agents/runs", JsonContent(ValidBody(workspaceId)));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.Content.ReadFromJsonAsync<Result<EnqueueAgentRunDto>>(JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.RunId.Should().NotBe(Guid.Empty);
        envelope.Value.Status.Should().Be(AgentRunStatus.Queued);
        envelope.Value.Attempt.Should().Be(1);
    }

    /// <summary>
    /// SocialIdeation sem handoff vigente retorna 409 Agents.HandoffStale.
    /// </summary>
    [Fact]
    public async Task EnqueueRun_WhenSocialIdeationHasNoCurrentHandoff_ShouldReturnConflict()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateHost(allowWrite: true, seedDossier: true, seedActiveRun: false, workspaceId).Client;
        var response = await client.PostAsync(
            "/api/v1/agents/runs",
            JsonContent(new
            {
                workspaceId,
                agentKind = "SocialIdeation",
                inputHash = "hash-social",
                correlationId = Guid.NewGuid(),
            }));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var envelope = await response.Content.ReadFromJsonAsync<Result<EnqueueAgentRunDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.HandoffStale.Code);
    }

    /// <summary>
    /// O POST declara EndpointSummary e os status HTTP do contrato.
    /// </summary>
    [Fact]
    public void EnqueueRun_ShouldDeclareOpenApiAttributes()
    {
        var method = typeof(AgentsController).GetMethod(nameof(AgentsController.EnqueueRun));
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

    /// <summary>
    /// Teto zero na classe do kind devolve 409 Agents.QuotaExceeded.
    /// </summary>
    [Fact]
    public async Task EnqueueRun_WhenQuotaExceeded_ShouldReturnConflict()
    {
        var workspaceId = Guid.NewGuid();
        var host = CreateHost(
            allowWrite: true,
            seedDossier: true,
            seedActiveRun: false,
            workspaceId,
            ceilings: new TenantAgentUsageCeilingsDto("Pro", 1_000_000, 200, 1_800, 0));
        var response = await host.Client.PostAsync("/api/v1/agents/runs", JsonContent(ValidBody(workspaceId)));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var envelope = await response.Content.ReadFromJsonAsync<Result<EnqueueAgentRunDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.QuotaExceeded.Code);
    }

    /// <summary>
    /// Com a política padrão desligada o POST devolve 403 Agents.AgentDisabled.
    /// </summary>
    [Fact]
    public async Task EnqueueRun_WhenAgentDisabled_ShouldReturnForbidden()
    {
        var workspaceId = Guid.NewGuid();
        var host = CreateHost(
            allowWrite: true,
            seedDossier: true,
            seedActiveRun: false,
            workspaceId,
            featurePolicy: new DisabledAgentsFeaturePolicy());
        var response = await host.Client.PostAsync("/api/v1/agents/runs", JsonContent(ValidBody(workspaceId)));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var envelope = await response.Content.ReadFromJsonAsync<Result<EnqueueAgentRunDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.AgentDisabled.Code);
    }

    /// <summary>
    /// Flag agents.geo desligada devolve 403 Agents.AgentDisabled no enqueue Geo.
    /// </summary>
    [Fact]
    public async Task EnqueueRun_WhenGeoDisabled_ShouldReturnForbidden()
    {
        var workspaceId = Guid.NewGuid();
        var host = CreateHost(
            allowWrite: true,
            seedDossier: true,
            seedActiveRun: false,
            workspaceId,
            featurePolicy: new GeoDisabledAgentsFeaturePolicy());
        var response = await host.Client.PostAsync(
            "/api/v1/agents/runs",
            JsonContent(new
            {
                workspaceId,
                agentKind = "Geo",
                inputHash = "hash-geo",
                correlationId = Guid.NewGuid(),
            }));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var envelope = await response.Content.ReadFromJsonAsync<Result<EnqueueAgentRunDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.AgentDisabled.Code);
    }

    /// <summary>
    /// Com dossiê e flags ligadas o POST Strategist devolve 200 com runId e status Queued.
    /// </summary>
    [Fact]
    public async Task EnqueueRun_WhenStrategistEnabled_ShouldReturnQueuedRun()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateHost(allowWrite: true, seedDossier: true, seedActiveRun: false, workspaceId).Client;
        var response = await client.PostAsync(
            "/api/v1/agents/runs",
            JsonContent(new
            {
                workspaceId,
                agentKind = "Strategist",
                inputHash = "strategy-v1",
                correlationId = Guid.NewGuid(),
            }));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.Content.ReadFromJsonAsync<Result<EnqueueAgentRunDto>>(JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.RunId.Should().NotBe(Guid.Empty);
        envelope.Value.Status.Should().Be(AgentRunStatus.Queued);
    }

    /// <summary>
    /// Flag agents.strategist desligada devolve 403 Agents.AgentDisabled no enqueue Strategist.
    /// </summary>
    [Fact]
    public async Task EnqueueRun_WhenStrategistDisabled_ShouldReturnForbidden()
    {
        var workspaceId = Guid.NewGuid();
        var host = CreateHost(
            allowWrite: true,
            seedDossier: true,
            seedActiveRun: false,
            workspaceId,
            featurePolicy: new StrategistDisabledAgentsFeaturePolicy());
        var response = await host.Client.PostAsync(
            "/api/v1/agents/runs",
            JsonContent(new
            {
                workspaceId,
                agentKind = "Strategist",
                inputHash = "strategy-v1",
                correlationId = Guid.NewGuid(),
            }));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var envelope = await response.Content.ReadFromJsonAsync<Result<EnqueueAgentRunDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(AgentsErrors.AgentDisabled.Code);
    }

    /// <summary>
    /// Replay de Succeeded devolve o snapshot mesmo com teto já estourado.
    /// </summary>
    [Fact]
    public async Task EnqueueRun_WhenSucceededReplayWithExhaustedQuota_ShouldReturnSnapshot()
    {
        var workspaceId = Guid.NewGuid();
        var host = CreateHost(
            allowWrite: true,
            seedDossier: true,
            seedActiveRun: false,
            workspaceId,
            seedSucceededRun: true,
            ceilings: new TenantAgentUsageCeilingsDto("Pro", 0, 0, 0, 0));
        var response = await host.Client.PostAsync("/api/v1/agents/runs", JsonContent(ValidBody(workspaceId)));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.Content.ReadFromJsonAsync<Result<EnqueueAgentRunDto>>(JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.Status.Should().Be(AgentRunStatus.Succeeded);
    }

    private HttpClient CreateClient(bool allowWrite) =>
        CreateHost(allowWrite, seedDossier: false, seedActiveRun: false, Guid.NewGuid()).Client;

    private RunHost CreateHost(
        bool allowWrite,
        bool seedDossier,
        bool seedActiveRun,
        Guid workspaceId,
        bool seedSucceededRun = false,
        TenantAgentUsageCeilingsDto? ceilings = null,
        IAgentsFeaturePolicy? featurePolicy = null)
    {
        var dossiers = new InMemoryClientDossierRepository();
        var runs = new InMemoryAgentRunRepository();
        var handoffs = new InMemoryAgentHandoffRepository();
        var ledger = new InMemoryAgentUsageLedgerRepository();
        Guid activeRunId = Guid.Empty;
        ceilings ??= new TenantAgentUsageCeilingsDto("Pro", 1_000_000, 200, 1_800, 100);
        if (seedDossier)
        {
            var dossier = ClientDossier.Create(
                workspaceId,
                "https://cliente.example/oferta",
                "Consultoria",
                "Agências",
                1000m,
                [AcquisitionChannel.MetaAds],
                "Brasil",
                null,
                [],
                [],
                []).Value;
            dossiers.AddAsync(dossier, CancellationToken.None).GetAwaiter().GetResult();
        }

        if (seedActiveRun)
        {
            var key = AgentRunIdempotencyKey.Create(workspaceId, AgentKind.Seo, "hash-1").Value;
            var run = AgentRun.Queue(workspaceId, AgentKind.Seo, key, Guid.NewGuid()).Value;
            activeRunId = run.Id;
            runs.AddAsync(run, CancellationToken.None).GetAwaiter().GetResult();
        }

        if (seedSucceededRun)
        {
            var key = AgentRunIdempotencyKey.Create(workspaceId, AgentKind.Seo, "hash-1").Value;
            var run = AgentRun.Queue(workspaceId, AgentKind.Seo, key, Guid.NewGuid()).Value;
            run.MarkRunning().IsSuccess.Should().BeTrue();
            run.Complete().IsSuccess.Should().BeTrue();
            runs.AddAsync(run, CancellationToken.None).GetAwaiter().GetResult();
        }

        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["TenantJwt:SecretKey"] = JwtTestKey,
                    ["Messaging:Enabled"] = "true",
                }));
            builder.ConfigureServices(services =>
            {
                services.AddScoped<Tenants.Application.Rbac.Services.IPermissionEvaluator>(_ =>
                    new TestPermissionEvaluator(allowWrite));
                services.AddScoped<Tenants.Application.Squads.Services.IUserPortfolioService>(sp => ActivatorUtilities.CreateInstance<TestPortfolio>(sp));
                services.AddSingleton(dossiers);
                services.AddSingleton(runs);
                services.AddScoped<IClientDossierRepository>(_ => dossiers);
                services.AddScoped<IAgentRunRepository>(_ => runs);
                services.AddScoped<IAgentHandoffRepository>(_ => handoffs);
                services.AddScoped<IAgentUsageLedgerRepository>(_ => ledger);
                services.AddScoped<IAgentRunEnqueueCommitter>(sp => ActivatorUtilities.CreateInstance<RecordingCommitter>(sp));
                services.AddSingleton<IMessagingFeatureGate>(sp => ActivatorUtilities.CreateInstance<EnabledMessagingGate>(sp));
                services.RemoveAll<IAgentsFeaturePolicy>();
                services.AddSingleton<IAgentsFeaturePolicy>(featurePolicy ?? new AlwaysEnabledAgentsFeaturePolicy());
                services.AddScoped<ITenantRepository>(_ => new FixedTenantRepository(ceilings.Tier));
                services.AddScoped<IPlanRepository>(_ => new FixedPlanRepository(ceilings));
            });
        }).CreateClient();

        client.DefaultRequestHeaders.Add("X-Tenant-Id", TestTenantId.ToString());
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateJwt());
        return new RunHost(client, activeRunId);
    }

    private static object ValidBody(Guid workspaceId) => new
    {
        workspaceId,
        agentKind = "Seo",
        inputHash = "hash-1",
        correlationId = Guid.NewGuid(),
    };

    private static StringContent JsonContent(object body) =>
        new(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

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

    private sealed record RunHost(HttpClient Client, Guid ActiveRunId);

    private sealed class EnabledMessagingGate : IMessagingFeatureGate
    {
        public bool IsEnabled => true;
    }

    private sealed class RecordingCommitter : IAgentRunEnqueueCommitter
    {
        public Task<Result> CommitQueuedAsync(
            AgentRun run,
            IntegrationOutboxMessage outboxMessage,
            IReadOnlyList<AgentUsageReservation> reservations,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class FixedTenantRepository : ITenantRepository
    {
        private readonly Tenant _tenant;

        public FixedTenantRepository(string tier)
        {
            var parsed = Enum.TryParse<SubscriptionTier>(tier, out var value) ? value : SubscriptionTier.Pro;
            _tenant = Tenant.Create("Agência Teste", "11222333000181", "agencia-teste", parsed).Value;
        }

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

    private sealed class FixedPlanRepository : IPlanRepository
    {
        private readonly SubscriptionPlan _plan;

        public FixedPlanRepository(TenantAgentUsageCeilingsDto ceilings)
        {
            var parsed = Enum.TryParse<SubscriptionTier>(ceilings.Tier, out var value) ? value : SubscriptionTier.Pro;
            _plan = SubscriptionPlan.Create(
                ceilings.Tier,
                "Plano de teste",
                parsed,
                99m,
                0,
                PlanLimits.Create(10, 15, 50_000m).Value,
                PlanFeatures.Create(false, false, true, false).Value,
                PlanAgentUsageLimits.Create(
                    ceilings.MonthlyLanguageTokens,
                    ceilings.MonthlyImages,
                    ceilings.MonthlyVideoSeconds,
                    ceilings.MonthlySiteCrawls).Value).Value;
        }

        public Task AddAsync(SubscriptionPlan entity, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Update(SubscriptionPlan entity) { }
        public void Remove(SubscriptionPlan entity) { }
        public Task<SubscriptionPlan?> GetByIdAsync(PlanId id, CancellationToken cancellationToken = default) => Task.FromResult<SubscriptionPlan?>(_plan);
        public Task<bool> ExistsByNameAsync(string name, PlanId? excludePlanId = null, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<SubscriptionPlan?> GetByTierAsync(SubscriptionTier tier, CancellationToken cancellationToken = default) => Task.FromResult<SubscriptionPlan?>(_plan);
    }

    private sealed class InMemoryAgentUsageLedgerRepository : IAgentUsageLedgerRepository
    {
        private readonly Dictionary<(int Year, int Month, AgentUsageClass Class), AgentUsageMonth> _months = [];
        private readonly List<AgentUsageReservation> _reservations = [];

        public Task<AgentUsageMonth> GetOrCreateMonthAsync(
            int year,
            int month,
            AgentUsageClass usageClass,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = (year, month, usageClass);
            if (!_months.TryGetValue(key, out var row))
            {
                row = AgentUsageMonth.Open(year, month, usageClass);
                _months[key] = row;
            }

            return Task.FromResult(row);
        }

        public Task AddReservationAsync(AgentUsageReservation reservation, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _reservations.Add(reservation);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AgentUsageReservation>> ListByRunIdAsync(
            Guid runId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AgentUsageReservation> listed = _reservations.Where(item => item.RunId == runId).ToList();
            return Task.FromResult(listed);
        }

        public Task UpdateMonthAsync(AgentUsageMonth month, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _months[(month.PeriodYear, month.PeriodMonth, month.Class)] = month;
            return Task.CompletedTask;
        }

        public Task UpdateReservationAsync(AgentUsageReservation reservation, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }

    private sealed class TestPermissionEvaluator(bool allowWrite) : Tenants.Application.Rbac.Services.IPermissionEvaluator
    {
        public Task<Result<bool>> HasPermissionAsync(
            Guid userId,
            TenantPermission permission,
            Tenants.Application.Rbac.Models.PermissionContext? context = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<bool>.Success(permission == TenantPermission.AgentsRunsWrite && allowWrite));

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

    private sealed class InMemoryClientDossierRepository : IClientDossierRepository
    {
        private readonly List<ClientDossier> _items = [];

        public Task<ClientDossier?> GetCurrentByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.FirstOrDefault(item =>
                item.WorkspaceId == workspaceId && item.Status == DossierStatus.Current));
        }

        public Task<IReadOnlyList<ClientDossier>> ListCurrentAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<ClientDossier> current = _items
                .Where(item => item.Status == DossierStatus.Current)
                .ToList();
            return Task.FromResult(current);
        }

        public Task AddAsync(ClientDossier dossier, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _items.Add(dossier);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(ClientDossier dossier, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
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

    private sealed class AlwaysEnabledAgentsFeaturePolicy : IAgentsFeaturePolicy
    {
        public Task<bool> IsRunEnabledAsync(Guid tenantId, AgentKind kind, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> IsDispatchKilledAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> IsPaidMutationsKilledAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> IsAutoApplyEnabledAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }

    private sealed class GeoDisabledAgentsFeaturePolicy : IAgentsFeaturePolicy
    {
        public Task<bool> IsRunEnabledAsync(Guid tenantId, AgentKind kind, CancellationToken cancellationToken = default) =>
            Task.FromResult(kind != AgentKind.Geo);

        public Task<bool> IsDispatchKilledAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> IsPaidMutationsKilledAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> IsAutoApplyEnabledAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }

    private sealed class StrategistDisabledAgentsFeaturePolicy : IAgentsFeaturePolicy
    {
        public Task<bool> IsRunEnabledAsync(Guid tenantId, AgentKind kind, CancellationToken cancellationToken = default) =>
            Task.FromResult(kind != AgentKind.Strategist);

        public Task<bool> IsDispatchKilledAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> IsPaidMutationsKilledAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> IsAutoApplyEnabledAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }
}
