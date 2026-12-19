using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Agents.Application.Dossiers.DTOs;
using Agents.Domain;
using Agents.Domain.Dossiers;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using NSubstitute;
using Tenants.Application.Auth.DTOs;
using UnitTests.Frontend.Common;
using WebApp.Services.Agents;
using WebApp.State;

namespace UnitTests.Frontend.Services;

/// <summary>
/// Testes do cliente HTTP <see cref="AgentsClient"/>.
/// A resposta sai de <see cref="TestHttpMessageHandler"/>. Nenhum teste instancia <c>DbContext</c>.
/// </summary>
public sealed class AgentsClientTests
{
    private readonly ITenantStateProvider _tenantStateProvider = Substitute.For<ITenantStateProvider>();
    private readonly ITenantSessionStateProvider _sessionStateProvider = Substitute.For<ITenantSessionStateProvider>();
    private readonly Guid _tenantId = Guid.NewGuid();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Configura tenant e sessão para os testes.
    /// </summary>
    public AgentsClientTests()
    {
        _tenantStateProvider.CurrentTenant.Returns(new TenantState(_tenantId, "Tenant", "tenant", null, TenantBranding.Default));
        _sessionStateProvider.CurrentSession.Returns(new AuthenticatedTenantUserDto(
            "token-dossie",
            "Bearer",
            3600,
            Guid.NewGuid(),
            "ana@agencia.example",
            "Ana",
            "Owner",
            _tenantId,
            "agencia",
            null));
    }

    /// <summary>
    /// GET envia o tenant, o bearer e lê o dossiê vigente.
    /// </summary>
    [Fact]
    public async Task GetClientDossierAsync_ShouldSendTenantHeaderAndDeserializeResult()
    {
        var workspaceId = Guid.NewGuid();
        var dto = SampleDto(workspaceId);

        string? capturedTenant = null;
        AuthenticationHeaderValue? authorization = null;
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/agents/dossiers/{workspaceId}");
            request.Headers.TryGetValues("X-Tenant-Id", out var values).Should().BeTrue();
            capturedTenant = values!.First();
            authorization = request.Headers.Authorization;
            return Json(Result<ClientDossierDto>.Success(dto));
        });

        var result = await CreateClient(handler).GetClientDossierAsync(workspaceId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Version.Should().Be(1);
        result.Value.Status.Should().Be(DossierStatus.Current);
        result.Value.Channels.Should().Equal(AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds);
        result.Value.Market.City.Should().Be("São Paulo");
        capturedTenant.Should().Be(_tenantId.ToString());
        authorization.Should().NotBeNull();
        authorization!.Scheme.Should().Be("Bearer");
        authorization.Parameter.Should().Be("token-dossie");
    }

    /// <summary>
    /// PUT grava o corpo da spec, sem id, versão ou status, e lê a revisão nova.
    /// </summary>
    [Fact]
    public async Task UpsertClientDossierAsync_ShouldPutCamelCaseBodyAndDeserializeResult()
    {
        var workspaceId = Guid.NewGuid();
        var dto = SampleDto(workspaceId) with { Version = 2 };
        string? body = null;
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Put);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/agents/dossiers/{workspaceId}");
            body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json(Result<ClientDossierDto>.Success(dto));
        });

        var result = await CreateClient(handler).UpsertClientDossierAsync(
            workspaceId,
            "https://cliente.example/oferta",
            "Consultoria de tráfego pago",
            "Agências de médio porte no Brasil",
            5000m,
            [AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds],
            "Brasil",
            "São Paulo",
            ["garantido"],
            ["Concorrente A"],
            ["resultado em 7 dias"]);

        result.IsSuccess.Should().BeTrue();
        result.Value.Version.Should().Be(2);
        body.Should().NotBeNull();
        using var document = JsonDocument.Parse(body!);
        var root = document.RootElement;
        root.GetProperty("siteUrl").GetString().Should().Be("https://cliente.example/oferta");
        root.GetProperty("offer").GetString().Should().Be("Consultoria de tráfego pago");
        root.GetProperty("icp").GetString().Should().Be("Agências de médio porte no Brasil");
        root.GetProperty("monthlyMediaBudget").GetDecimal().Should().Be(5000m);
        root.GetProperty("channels").EnumerateArray().Select(item => item.GetString())
            .Should().Equal("OrganicInstagram", "MetaAds");
        root.GetProperty("market").GetProperty("country").GetString().Should().Be("Brasil");
        root.GetProperty("market").GetProperty("city").GetString().Should().Be("São Paulo");
        root.GetProperty("restrictions").GetProperty("forbiddenTerms").EnumerateArray().Select(item => item.GetString())
            .Should().Equal("garantido");
        root.GetProperty("restrictions").GetProperty("competitors").EnumerateArray().Select(item => item.GetString())
            .Should().Equal("Concorrente A");
        root.GetProperty("restrictions").GetProperty("disallowedClaims").EnumerateArray().Select(item => item.GetString())
            .Should().Equal("resultado em 7 dias");
        root.TryGetProperty("id", out _).Should().BeFalse();
        root.TryGetProperty("version", out _).Should().BeFalse();
        root.TryGetProperty("status", out _).Should().BeFalse();
    }

    /// <summary>
    /// O envelope de contrato inválido chega com o código estável.
    /// </summary>
    [Fact]
    public async Task UpsertClientDossierAsync_WhenEnvelopeIsDossierInvalid_ShouldReturnThatCode()
    {
        var workspaceId = Guid.NewGuid();
        var handler = new TestHttpMessageHandler((_, _) =>
            Json(Result<ClientDossierDto>.Failure(AgentsErrors.DossierInvalid), HttpStatusCode.BadRequest));

        var result = await CreateClient(handler).UpsertClientDossierAsync(
            workspaceId,
            "http://cliente.example",
            "Oferta",
            "ICP",
            0m,
            [],
            "Brasil",
            null,
            [],
            [],
            []);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        result.Error.Description.Should().Be(AgentsErrors.DossierInvalid.Description);
    }

    /// <summary>
    /// Workspace vazio falha antes de abrir a rede.
    /// </summary>
    [Fact]
    public async Task GetAndUpsert_WhenWorkspaceIsEmpty_ShouldFailBeforeHttp()
    {
        var called = false;
        var handler = new TestHttpMessageHandler((_, _) =>
        {
            called = true;
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var client = CreateClient(handler);

        var get = await client.GetClientDossierAsync(Guid.Empty);
        var put = await client.UpsertClientDossierAsync(
            Guid.Empty,
            "https://cliente.example",
            "Oferta",
            "ICP",
            0m,
            [],
            "Brasil",
            null,
            [],
            [],
            []);

        called.Should().BeFalse();
        get.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        put.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
    }

    /// <summary>
    /// Corpo JSON nulo vira falha de borda, sem lançar.
    /// </summary>
    [Fact]
    public async Task GetClientDossierAsync_WhenBodyIsNull_ShouldReturnInvalidResponse()
    {
        var handler = new TestHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("null", System.Text.Encoding.UTF8, "application/json"),
        });

        var result = await CreateClient(handler).GetClientDossierAsync(Guid.NewGuid());

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Agents.InvalidResponse");
    }

    /// <summary>
    /// Falha de transporte vira código de borda, sem lançar.
    /// </summary>
    [Fact]
    public async Task GetClientDossierAsync_WhenTransportFails_ShouldReturnNetworkError()
    {
        var handler = new TestHttpMessageHandler((_, _) => throw new HttpRequestException("offline"));

        var result = await CreateClient(handler).GetClientDossierAsync(Guid.NewGuid());

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Agents.NetworkError");
        result.Error.Description.Should().Contain("offline");
    }

    private AgentsClient CreateClient(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") }, _tenantStateProvider, _sessionStateProvider);

    private static HttpResponseMessage Json<T>(Result<T> payload, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), System.Text.Encoding.UTF8, "application/json"),
        };

    private static ClientDossierDto SampleDto(Guid workspaceId) =>
        new(
            Guid.Parse("3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910"),
            workspaceId,
            1,
            DossierStatus.Current,
            "https://cliente.example/oferta",
            "Consultoria de tráfego pago",
            "Agências de médio porte no Brasil",
            5000m,
            [AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds],
            new DossierMarketDto("Brasil", "São Paulo"),
            new DossierRestrictionsDto(["garantido"], ["Concorrente A"], ["resultado em 7 dias"]));
}
