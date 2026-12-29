using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Application.Dossiers.DTOs;
using Agents.Domain.Dossiers;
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
/// Testes de aceitação para PUT e GET /api/v1/agents/dossiers/{workspaceId} (Subfase 2.2).
/// </summary>
public sealed class AgentsDossierEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private static readonly Guid TestTenantId = Guid.NewGuid();
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private const string JwtTestKey = "agents-dossier-test-jwt-key-minimum-32-characters";

    /// <summary>
    /// Inicializa a suíte com a fábrica Web.
    /// </summary>
    /// <param name="factory">Fábrica de aplicação.</param>
    public AgentsDossierEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Sem autenticação o PUT retorna 401.
    /// </summary>
    [Fact]
    public async Task UpsertDossier_WithoutAuthentication_ShouldReturnUnauthorized()
    {
        var client = _factory.CreateClient();
        var response = await client.PutAsync(
            $"/api/v1/agents/dossiers/{Guid.NewGuid()}",
            JsonContent(ValidRequest()));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var envelope = await response.Content.ReadFromJsonAsync<Result<ClientDossierDto>>(JsonOptions);
        envelope.Should().NotBeNull();
        envelope!.IsFailure.Should().BeTrue();
        envelope.Error.Code.Should().Be("Auth.Unauthorized");
    }

    /// <summary>
    /// Sem autenticação o GET retorna 401.
    /// </summary>
    [Fact]
    public async Task GetDossier_WithoutAuthentication_ShouldReturnUnauthorized()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync($"/api/v1/agents/dossiers/{Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var envelope = await response.Content.ReadFromJsonAsync<Result<ClientDossierDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Auth.Unauthorized");
    }

    /// <summary>
    /// Workspace vazio no PUT retorna 400 Agents.WorkspaceRequired.
    /// </summary>
    [Fact]
    public async Task UpsertDossier_WhenWorkspaceEmpty_ShouldReturnBadRequest()
    {
        var client = CreateClient(allowRead: true, allowWrite: true);

        var response = await client.PutAsync(
            $"/api/v1/agents/dossiers/{Guid.Empty}",
            JsonContent(ValidRequest()));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var envelope = await response.Content.ReadFromJsonAsync<Result<ClientDossierDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Agents.WorkspaceRequired");
    }

    /// <summary>
    /// URL http e canal desconhecido retornam 400 Agents.DossierInvalid.
    /// </summary>
    [Fact]
    public async Task UpsertDossier_WhenContractInvalid_ShouldReturnBadRequest()
    {
        var client = CreateClient(allowRead: true, allowWrite: true);
        var workspaceId = Guid.NewGuid();

        var httpUrl = await client.PutAsync(
            $"/api/v1/agents/dossiers/{workspaceId}",
            JsonContent(ValidRequest() with { SiteUrl = "http://cliente.example/oferta" }));
        httpUrl.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await httpUrl.Content.ReadFromJsonAsync<Result<ClientDossierDto>>(JsonOptions))!
            .Error.Code.Should().Be("Agents.DossierInvalid");

        var unknownChannel = await client.PutAsync(
            $"/api/v1/agents/dossiers/{workspaceId}",
            new StringContent(
                """
                {
                  "siteUrl": "https://cliente.example/oferta",
                  "offer": "Consultoria de tráfego pago",
                  "icp": "Agências de médio porte no Brasil",
                  "monthlyMediaBudget": 5000,
                  "channels": ["NotAChannel"],
                  "market": { "country": "Brasil", "city": "São Paulo" }
                }
                """,
                Encoding.UTF8,
                "application/json"));
        unknownChannel.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await unknownChannel.Content.ReadFromJsonAsync<Result<ClientDossierDto>>(JsonOptions))!
            .Error.Code.Should().Be("Agents.DossierInvalid");
    }

    /// <summary>
    /// Sem agents.dossier.write o PUT retorna 403.
    /// </summary>
    [Fact]
    public async Task UpsertDossier_WhenForbidden_ShouldReturnForbidden()
    {
        var client = CreateClient(allowRead: true, allowWrite: false);

        var response = await client.PutAsync(
            $"/api/v1/agents/dossiers/{Guid.NewGuid()}",
            JsonContent(ValidRequest()));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var envelope = await response.Content.ReadFromJsonAsync<Result<ClientDossierDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Auth.Forbidden");
    }

    /// <summary>
    /// Sem agents.read o GET retorna 403.
    /// </summary>
    [Fact]
    public async Task GetDossier_WhenForbidden_ShouldReturnForbidden()
    {
        var client = CreateClient(allowRead: false, allowWrite: true);

        var response = await client.GetAsync($"/api/v1/agents/dossiers/{Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var envelope = await response.Content.ReadFromJsonAsync<Result<ClientDossierDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Auth.Forbidden");
    }

    /// <summary>
    /// Sem linha o GET retorna 404 Agents.DossierNotFound.
    /// </summary>
    [Fact]
    public async Task GetDossier_WhenMissing_ShouldReturnNotFound()
    {
        var client = CreateClient(allowRead: true, allowWrite: true);

        var response = await client.GetAsync($"/api/v1/agents/dossiers/{Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var envelope = await response.Content.ReadFromJsonAsync<Result<ClientDossierDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Agents.DossierNotFound");
    }

    /// <summary>
    /// A primeira gravação nasce na versão 1. A segunda deixa só a nova vigente no GET.
    /// </summary>
    [Fact]
    public async Task UpsertDossier_ThenGet_ShouldKeepOnlyTheNewCurrentVersion()
    {
        var client = CreateClient(allowRead: true, allowWrite: true);
        var workspaceId = Guid.NewGuid();

        var firstResponse = await client.PutAsync(
            $"/api/v1/agents/dossiers/{workspaceId}",
            JsonContent(ValidRequest()));
        firstResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var first = (await firstResponse.Content.ReadFromJsonAsync<Result<ClientDossierDto>>(JsonOptions))!;
        first.IsSuccess.Should().BeTrue();
        first.Value.Version.Should().Be(1);
        first.Value.Status.Should().Be(DossierStatus.Current);
        first.Value.WorkspaceId.Should().Be(workspaceId);
        first.Value.Channels.Should().Equal(AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds);

        var secondResponse = await client.PutAsync(
            $"/api/v1/agents/dossiers/{workspaceId}",
            JsonContent(ValidRequest() with { Offer = "Oferta revisada", MonthlyMediaBudget = 8000m }));
        secondResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var second = (await secondResponse.Content.ReadFromJsonAsync<Result<ClientDossierDto>>(JsonOptions))!;
        second.Value.Version.Should().Be(2);
        second.Value.Offer.Should().Be("Oferta revisada");
        second.Value.Id.Should().NotBe(first.Value.Id);

        var getResponse = await client.GetAsync($"/api/v1/agents/dossiers/{workspaceId}");
        getResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var current = (await getResponse.Content.ReadFromJsonAsync<Result<ClientDossierDto>>(JsonOptions))!;
        current.Value.Id.Should().Be(second.Value.Id);
        current.Value.Version.Should().Be(2);
        current.Value.Status.Should().Be(DossierStatus.Current);
        current.Value.Offer.Should().Be("Oferta revisada");
    }

    /// <summary>
    /// PUT e GET declaram EndpointSummary e ProducesResponseType 200, 400 e 404.
    /// </summary>
    [Fact]
    public void DossierActions_ShouldDeclareOpenApiAttributes()
    {
        AssertOpenApi(typeof(AgentsController).GetMethod(nameof(AgentsController.UpsertDossier)));
        AssertOpenApi(typeof(AgentsController).GetMethod(nameof(AgentsController.GetDossier)));
    }

    private static void AssertOpenApi(MethodInfo? method)
    {
        method.Should().NotBeNull();
        method!.GetCustomAttributes<EndpointSummaryAttribute>().Should().NotBeEmpty();
        var produces = method.GetCustomAttributes<ProducesResponseTypeAttribute>().ToList();
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status200OK);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status400BadRequest);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status404NotFound);
    }

    private HttpClient CreateClient(bool allowRead, bool allowWrite)
    {
        var dossiers = new InMemoryClientDossierRepository();
        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["TenantJwt:SecretKey"] = JwtTestKey }));
            builder.ConfigureServices(services =>
            {
                services.AddScoped<Tenants.Application.Rbac.Services.IPermissionEvaluator>(_ =>
                    new TestPermissionEvaluator(allowRead, allowWrite));
                services.AddScoped<Tenants.Application.Squads.Services.IUserPortfolioService>(sp => ActivatorUtilities.CreateInstance<TestPortfolio>(sp));
                services.AddSingleton(dossiers);
                services.AddScoped<IClientDossierRepository>(_ => dossiers);
                services.AddScoped<IAgentsUnitOfWork>(sp => ActivatorUtilities.CreateInstance<NoOpAgentsUnitOfWork>(sp));
            });
        }).CreateClient();

        client.DefaultRequestHeaders.Add("X-Tenant-Id", TestTenantId.ToString());
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateJwt());
        return client;
    }

    private static UpsertClientDossierRequest ValidRequest() =>
        new(
            "https://cliente.example/oferta",
            "Consultoria de tráfego pago",
            "Agências de médio porte no Brasil",
            5000m,
            ["OrganicInstagram", "MetaAds"],
            new DossierMarketRequest("Brasil", "São Paulo"),
            new DossierRestrictionsRequest(["garantido"], ["Concorrente A"], ["resultado em 7 dias"]));

    private static StringContent JsonContent(UpsertClientDossierRequest request) =>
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

    private sealed class TestPermissionEvaluator(bool allowRead, bool allowWrite) : Tenants.Application.Rbac.Services.IPermissionEvaluator
    {
        public Task<Result<bool>> HasPermissionAsync(
            Guid userId,
            TenantPermission permission,
            Tenants.Application.Rbac.Models.PermissionContext? context = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<bool>.Success(
                (permission == TenantPermission.AgentsRead && allowRead)
                || (permission == TenantPermission.AgentsDossierWrite && allowWrite)));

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

    private sealed class InMemoryClientDossierRepository : IClientDossierRepository
    {
        private readonly List<ClientDossier> _items = [];

        public Task<ClientDossier?> GetCurrentByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ClientDossier? current = null;
            foreach (var item in _items)
            {
                if (item.WorkspaceId != workspaceId || item.Status != DossierStatus.Current)
                {
                    continue;
                }

                if (current is null || item.Version > current.Version)
                {
                    current = item;
                }
            }

            return Task.FromResult(current);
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

        public Task UpdateAsync(ClientDossier dossier, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var index = _items.FindIndex(item => item.Id == dossier.Id);
            if (index < 0)
            {
                _items.Add(dossier);
            }
            else if (!ReferenceEquals(_items[index], dossier))
            {
                _items[index] = dossier;
            }

            return Task.CompletedTask;
        }
    }
}
