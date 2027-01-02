using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Agents.Application.Abstractions;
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
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Ideation;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Tenants.Application.Workspaces.Repositories;
using WebApi.Controllers.v1;
using WebApi.Social;
using Xunit;

namespace AcceptanceTests.Endpoints;

/// <summary>
/// Testes de aceitação das rotas de pacote de ideias (roadmap 02, fase 2).
/// </summary>
public sealed class SocialIdeaPackEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private static readonly Guid TestTenantId = Guid.NewGuid();
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private const string JwtTestKey = "social-idea-pack-test-jwt-key-min-32ch";

    /// <summary>
    /// Inicializa a suíte com a fábrica Web.
    /// </summary>
    /// <param name="factory">Fábrica de aplicação.</param>
    public SocialIdeaPackEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Flag desligada devolve Agents.AgentDisabled.
    /// </summary>
    [Fact]
    public async Task GenerateIdeaPack_WhenFlagDisabled_ShouldReturn403()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateClient(workspaceId, flagsEnabled: false, strategyId: Guid.NewGuid());

        var response = await client.PostAsync("/api/v1/social/idea-packs:generate", BuildBody(workspaceId));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var envelope = JsonSerializer.Deserialize<Result<IdeaPackGenerationAcceptedDto>>(
            await response.Content.ReadAsStringAsync(),
            JsonOptions);
        envelope!.Error!.Code.Should().Be("Agents.AgentDisabled");
    }

    /// <summary>
    /// Sem estratégia vigente devolve Social.StrategyRequired.
    /// </summary>
    [Fact]
    public async Task GenerateIdeaPack_WithoutStrategy_ShouldReturn422()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateClient(workspaceId, flagsEnabled: true, strategyId: null);

        var response = await client.PostAsync("/api/v1/social/idea-packs:generate", BuildBody(workspaceId));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var envelope = JsonSerializer.Deserialize<Result<IdeaPackGenerationAcceptedDto>>(
            await response.Content.ReadAsStringAsync(),
            JsonOptions);
        envelope!.Error!.Code.Should().Be(SocialErrors.StrategyRequired.Code);
    }

    /// <summary>
    /// Pacote inexistente devolve Social.IdeaPackNotFound.
    /// </summary>
    [Fact]
    public async Task GetIdeaPack_WhenMissing_ShouldReturn404()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateClient(workspaceId, flagsEnabled: true, strategyId: Guid.NewGuid());

        var response = await client.GetAsync($"/api/v1/social/idea-packs/{Guid.NewGuid()}?workspaceId={workspaceId}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var envelope = JsonSerializer.Deserialize<Result<ContentIdeaPackDto>>(
            await response.Content.ReadAsStringAsync(),
            JsonOptions);
        envelope!.Error!.Code.Should().Be(SocialErrors.IdeaPackNotFound.Code);
    }

    /// <summary>
    /// Sem social.copilot.generate o POST retorna 403.
    /// </summary>
    [Fact]
    public async Task GenerateIdeaPack_WithoutPermission_ShouldReturn403()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateClient(
            workspaceId,
            flagsEnabled: true,
            strategyId: Guid.NewGuid(),
            allowGenerate: false);

        var response = await client.PostAsync("/api/v1/social/idea-packs:generate", BuildBody(workspaceId));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var envelope = JsonSerializer.Deserialize<Result<IdeaPackGenerationAcceptedDto>>(
            await response.Content.ReadAsStringAsync(),
            JsonOptions);
        envelope!.Error!.Code.Should().Be("Auth.Forbidden");
    }

    /// <summary>
    /// Sem social.read o GET retorna 403.
    /// </summary>
    [Fact]
    public async Task GetIdeaPack_WithoutPermission_ShouldReturn403()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateClient(
            workspaceId,
            flagsEnabled: true,
            strategyId: Guid.NewGuid(),
            allowRead: false);

        var response = await client.GetAsync($"/api/v1/social/idea-packs/{Guid.NewGuid()}?workspaceId={workspaceId}");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var envelope = JsonSerializer.Deserialize<Result<ContentIdeaPackDto>>(
            await response.Content.ReadAsStringAsync(),
            JsonOptions);
        envelope!.Error!.Code.Should().Be("Auth.Forbidden");
    }

    /// <summary>
    /// Corrida sem pacote devolve Social.IdeaPackNotFound.
    /// </summary>
    [Fact]
    public async Task GetIdeaPackByRun_WhenMissing_ShouldReturn404()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateClient(workspaceId, flagsEnabled: true, strategyId: Guid.NewGuid());

        var response = await client.GetAsync(
            $"/api/v1/social/idea-packs?workspaceId={workspaceId}&runId={Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var envelope = JsonSerializer.Deserialize<Result<ContentIdeaPackDto>>(
            await response.Content.ReadAsStringAsync(),
            JsonOptions);
        envelope!.Error!.Code.Should().Be(SocialErrors.IdeaPackNotFound.Code);
    }

    /// <summary>
    /// Listagem por intervalo devolve coleção vazia quando não há pacotes.
    /// </summary>
    [Fact]
    public async Task ListIdeaPacks_WhenEmpty_ShouldReturn200()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateClient(workspaceId, flagsEnabled: true, strategyId: Guid.NewGuid());

        var response = await client.GetAsync(
            $"/api/v1/social/idea-packs?workspaceId={workspaceId}&from=2026-11-01&to=2026-11-30");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = JsonSerializer.Deserialize<Result<IReadOnlyList<ContentIdeaPackDto>>>(
            await response.Content.ReadAsStringAsync(),
            JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.Should().BeEmpty();
    }

    /// <summary>
    /// Sem social.read a listagem retorna 403.
    /// </summary>
    [Fact]
    public async Task ListIdeaPacks_WithoutPermission_ShouldReturn403()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateClient(
            workspaceId,
            flagsEnabled: true,
            strategyId: Guid.NewGuid(),
            allowRead: false);

        var response = await client.GetAsync(
            $"/api/v1/social/idea-packs?workspaceId={workspaceId}&from=2026-11-01&to=2026-11-30");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var envelope = JsonSerializer.Deserialize<Result<IReadOnlyList<ContentIdeaPackDto>>>(
            await response.Content.ReadAsStringAsync(),
            JsonOptions);
        envelope!.Error!.Code.Should().Be("Auth.Forbidden");
    }

    /// <summary>
    /// Endpoints declaram OpenAPI.
    /// </summary>
    [Fact]
    public void IdeaPackEndpoints_ShouldDeclareOpenApiAttributes()
    {
        AssertOpenApi(nameof(SocialController.GenerateIdeaPack));
        AssertOpenApi(nameof(SocialController.GetIdeaPack));
        AssertOpenApi(nameof(SocialController.GetIdeaPackByRun));
        AssertOpenApi(nameof(SocialController.ReviseIdeaPackIdea));
        AssertOpenApi(nameof(SocialController.DropIdeaPackIdea));
        AssertOpenApi(nameof(SocialController.SubmitIdeaPack));
        AssertOpenApi(nameof(SocialController.ApproveIdeaPack));
        AssertOpenApi(nameof(SocialController.RejectIdeaPack));
        AssertOpenApi(nameof(SocialController.RequestIdeaPackChanges));
        AssertOpenApi(nameof(SocialController.MaterializeIdeaPack));
    }

    /// <summary>
    /// Sem social.copilot.generate a revisão retorna 403.
    /// </summary>
    [Fact]
    public async Task ReviseIdeaPack_WithoutPermission_ShouldReturn403()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateClient(
            workspaceId,
            flagsEnabled: true,
            strategyId: Guid.NewGuid(),
            allowGenerate: false);

        var response = await client.PostAsync(
            $"/api/v1/social/idea-packs/{Guid.NewGuid()}/ideas/{Guid.NewGuid()}:revise?workspaceId={workspaceId}",
            new StringContent(
                """{"hook":"Gancho","angle":"Angulo","cta":"CTA","visualDirection":"Direcao"}""",
                Encoding.UTF8,
                "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    /// <summary>
    /// Pacote inexistente na revisão devolve Social.IdeaPackNotFound.
    /// </summary>
    [Fact]
    public async Task ReviseIdeaPack_WhenMissing_ShouldReturn404()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateClient(workspaceId, flagsEnabled: true, strategyId: Guid.NewGuid());

        var response = await client.PostAsync(
            $"/api/v1/social/idea-packs/{Guid.NewGuid()}/ideas/{Guid.NewGuid()}:revise?workspaceId={workspaceId}",
            new StringContent(
                """{"hook":"Gancho","angle":"Angulo","cta":"CTA","visualDirection":"Direcao"}""",
                Encoding.UTF8,
                "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var envelope = JsonSerializer.Deserialize<Result<IdeaPackMutationDto>>(
            await response.Content.ReadAsStringAsync(),
            JsonOptions);
        envelope!.Error!.Code.Should().Be(SocialErrors.IdeaPackNotFound.Code);
    }

    private static void AssertOpenApi(string methodName)
    {
        var method = typeof(SocialController).GetMethod(
            methodName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
        method.Should().NotBeNull();
        method!.GetCustomAttributes<EndpointSummaryAttribute>().Should().NotBeEmpty();
        var statusCodes = method.GetCustomAttributes<ProducesResponseTypeAttribute>().Select(a => a.StatusCode).ToList();
        statusCodes.Should().Contain(StatusCodes.Status200OK);
        statusCodes.Should().Contain(StatusCodes.Status401Unauthorized);
        statusCodes.Should().Contain(StatusCodes.Status403Forbidden);
    }

    private HttpClient CreateClient(
        Guid workspaceId,
        bool flagsEnabled,
        Guid? strategyId,
        bool allowGenerate = true,
        bool allowRead = true)
    {
        var workspaceRepo = new FakeWorkspaceRepository();
        workspaceRepo.Items.Add(Workspace.Create(workspaceId, "Cliente", "123.456.789-09", 1000m, "Varejo").Value);

        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["TenantJwt:SecretKey"] = JwtTestKey }));
            builder.ConfigureServices(services =>
            {
                services.AddScoped<Tenants.Application.Rbac.Services.IPermissionEvaluator>(_ =>
                    new TestPermissionEvaluator(allowGenerate, allowRead));
                services.AddScoped<Tenants.Application.Squads.Services.IUserPortfolioService>(_ => new TestPortfolio());
                services.AddScoped<IWorkspaceRepository>(_ => workspaceRepo);
                services.AddScoped<IAgentsFeaturePolicy>(_ => new StubFeaturePolicy(flagsEnabled));
                services.AddScoped<ISocialIdeationInputAssembler>(_ => new StubAssembler(strategyId));
                services.AddScoped<IContentIdeaPackRepository>(_ => new EmptyPackRepository());
            });
        }).CreateClient();

        client.DefaultRequestHeaders.Add("X-Tenant-Id", TestTenantId.ToString());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwt());
        return client;
    }

    private static StringContent BuildBody(Guid workspaceId) =>
        new(
            JsonSerializer.Serialize(new GenerateIdeaPackRequest(
                workspaceId,
                new DateOnly(2026, 11, 2),
                new DateOnly(2026, 11, 6),
                "America/Sao_Paulo",
                5)),
            Encoding.UTF8,
            "application/json");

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

    private sealed class TestPermissionEvaluator(bool allowGenerate, bool allowRead)
        : Tenants.Application.Rbac.Services.IPermissionEvaluator
    {
        public Task<Result<bool>> HasPermissionAsync(
            Guid userId,
            TenantPermission permission,
            Tenants.Application.Rbac.Models.PermissionContext? context = null,
            CancellationToken cancellationToken = default)
        {
            if (permission == TenantPermission.SocialCopilotGenerate)
            {
                return Task.FromResult(Result<bool>.Success(allowGenerate));
            }

            if (permission == TenantPermission.SocialRead)
            {
                return Task.FromResult(Result<bool>.Success(allowRead));
            }

            return Task.FromResult(Result<bool>.Success(true));
        }

        public IReadOnlySet<TenantPermission> GetPermissionsForRole(TenantRole role) => new HashSet<TenantPermission>();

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

    private sealed class FakeWorkspaceRepository : IWorkspaceRepository
    {
        public List<Workspace> Items { get; } = [];

        public Task<Workspace?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(w => w.Id == id));

        public Task<IReadOnlyList<Workspace>> GetAllAsync(bool? activeOnly = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Workspace>>(Items);

        public Task<bool> ExistsByCnpjOrCpfAsync(string cnpjOrCpf, Guid? excludeId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<int> CountActiveAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Count(w => w.IsActive));

        public Task AddAsync(Workspace workspace, CancellationToken cancellationToken = default)
        {
            Items.Add(workspace);
            return Task.CompletedTask;
        }

        public void Update(Workspace workspace)
        {
        }
    }

    private sealed class StubFeaturePolicy(bool enabled) : IAgentsFeaturePolicy
    {
        public Task<bool> IsRunEnabledAsync(Guid tenantId, AgentKind kind, CancellationToken cancellationToken = default) =>
            Task.FromResult(enabled);

        public Task<bool> IsDispatchKilledAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> IsPaidMutationsKilledAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> IsAutoApplyEnabledAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }

    private sealed class StubAssembler(Guid? strategyId) : ISocialIdeationInputAssembler
    {
        public Task<Result<SocialPublishing.Application.Ideation.SocialIdeationDossier>> AssembleAsync(
            ContentIdeaPackGeneration generation,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<SocialPublishing.Application.Ideation.SocialIdeationDossier>.Failure(SocialErrors.StrategyRequired));

        public Task<Result<Guid>> GetCurrentStrategyProposalIdAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                strategyId is Guid id
                    ? Result<Guid>.Success(id)
                    : Result<Guid>.Failure(SocialErrors.StrategyRequired));
    }

    private sealed class EmptyPackRepository : IContentIdeaPackRepository
    {
        public Task<ContentIdeaPack?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<ContentIdeaPack?>(null);

        public Task<ContentIdeaPack?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default) =>
            Task.FromResult<ContentIdeaPack?>(null);

        public Task<IReadOnlyList<ContentIdeaPack>> ListApprovedByWorkspaceAndRangeAsync(
            Guid workspaceId,
            DateOnly rangeStart,
            DateOnly rangeEnd,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ContentIdeaPack>>([]);

        public Task AddAsync(ContentIdeaPack pack, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task DeleteAsync(ContentIdeaPack pack, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<ContentIdeaPack?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
            GetByIdAsync(id, cancellationToken);

        public Task UpdateAsync(ContentIdeaPack pack, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<ContentIdeaPack>> ListByWorkspaceAndStatusAsync(
            Guid workspaceId,
            ContentIdeaPackStatus status,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ContentIdeaPack>>([]);
    }
}
