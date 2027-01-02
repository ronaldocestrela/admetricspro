using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Agents.Application.Dossiers.DTOs;
using Agents.Application.Handoffs.DTOs;
using Agents.Application.Proposals.DTOs;
using Agents.Application.Runs.DTOs;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Handoffs;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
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

    /// <summary>
    /// GET lista as corridas do workspace com tenant e bearer.
    /// </summary>
    [Fact]
    public async Task ListAgentRunsAsync_ShouldSendTenantHeaderAndDeserializeResult()
    {
        var workspaceId = Guid.NewGuid();
        var run = SampleRun(workspaceId);
        string? capturedTenant = null;
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/agents/runs?workspaceId={workspaceId}");
            request.Headers.TryGetValues("X-Tenant-Id", out var values).Should().BeTrue();
            capturedTenant = values!.First();
            request.Headers.Authorization!.Parameter.Should().Be("token-dossie");
            return Json(Result<IReadOnlyList<AgentRunDto>>.Success([run]));
        });

        var result = await CreateClient(handler).ListAgentRunsAsync(workspaceId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].RunId.Should().Be(run.RunId);
        result.Value[0].Status.Should().Be(AgentRunStatus.Queued);
        capturedTenant.Should().Be(_tenantId.ToString());
    }

    /// <summary>
    /// GET consulta o snapshot da corrida com tenant e bearer.
    /// </summary>
    [Fact]
    public async Task GetAgentRunAsync_ShouldSendTenantHeaderAndDeserializeResult()
    {
        var workspaceId = Guid.NewGuid();
        var run = SampleRun(workspaceId);
        string? capturedTenant = null;
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/agents/runs/{run.RunId}?workspaceId={workspaceId}");
            request.Headers.TryGetValues("X-Tenant-Id", out var values).Should().BeTrue();
            capturedTenant = values!.First();
            request.Headers.Authorization!.Parameter.Should().Be("token-dossie");
            return Json(Result<AgentRunDto>.Success(run));
        });

        var result = await CreateClient(handler).GetAgentRunAsync(run.RunId, workspaceId);

        result.IsSuccess.Should().BeTrue();
        result.Value.RunId.Should().Be(run.RunId);
        result.Value.Status.Should().Be(AgentRunStatus.Queued);
        capturedTenant.Should().Be(_tenantId.ToString());
    }

    /// <summary>
    /// Identificadores vazios falham antes de abrir a rede.
    /// </summary>
    [Fact]
    public async Task GetAgentRunAsync_WhenIdsAreEmpty_ShouldFailBeforeHttp()
    {
        var called = false;
        var handler = new TestHttpMessageHandler((_, _) =>
        {
            called = true;
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var client = CreateClient(handler);

        var emptyWorkspace = await client.GetAgentRunAsync(Guid.NewGuid(), Guid.Empty);
        var emptyRun = await client.GetAgentRunAsync(Guid.Empty, Guid.NewGuid());

        called.Should().BeFalse();
        emptyWorkspace.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        emptyRun.Error.Code.Should().Be(AgentsErrors.RunNotFound.Code);
    }

    /// <summary>
    /// Corpo JSON nulo na consulta da corrida vira falha de borda, sem lançar.
    /// </summary>
    [Fact]
    public async Task GetAgentRunAsync_WhenBodyIsNull_ShouldReturnInvalidResponse()
    {
        var handler = new TestHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("null", System.Text.Encoding.UTF8, "application/json"),
        });

        var result = await CreateClient(handler).GetAgentRunAsync(Guid.NewGuid(), Guid.NewGuid());

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Agents.InvalidResponse");
    }

    /// <summary>
    /// Falha de transporte na consulta da corrida vira código de borda, sem lançar.
    /// </summary>
    [Fact]
    public async Task GetAgentRunAsync_WhenTransportFails_ShouldReturnNetworkError()
    {
        var handler = new TestHttpMessageHandler((_, _) => throw new HttpRequestException("offline"));

        var result = await CreateClient(handler).GetAgentRunAsync(Guid.NewGuid(), Guid.NewGuid());

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Agents.NetworkError");
        result.Error.Description.Should().Contain("offline");
    }

    /// <summary>
    /// GET lista as propostas pendentes do workspace.
    /// </summary>
    [Fact]
    public async Task ListPendingProposalsAsync_ShouldDeserializePendingPayload()
    {
        var workspaceId = Guid.NewGuid();
        var pending = SamplePending(workspaceId);
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/agents/proposals?workspaceId={workspaceId}");
            return Json(Result<IReadOnlyList<PendingAgentProposalDto>>.Success([pending]));
        });

        var result = await CreateClient(handler).ListPendingProposalsAsync(workspaceId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].ProposalId.Should().Be(pending.ProposalId);
        result.Value[0].PayloadJson.Should().Be(pending.PayloadJson);
        result.Value[0].Status.Should().Be(ProposalStatus.PendingApproval);
    }

    /// <summary>
    /// GET lê a proposta aprovada vigente do kind informado.
    /// </summary>
    [Fact]
    public async Task GetCurrentApprovedProposalAsync_ShouldDeserializeCurrentStrategy()
    {
        var workspaceId = Guid.NewGuid();
        var dto = new CurrentApprovedProposalDto(
            Guid.NewGuid(),
            workspaceId,
            AgentKind.Strategist,
            Guid.NewGuid(),
            1,
            ProposalStatus.Approved,
            """{"schema":"agents.strategy.v1"}""",
            Guid.NewGuid(),
            DateTime.UtcNow,
            null);
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri!.PathAndQuery.Should().Be(
                $"/api/v1/agents/proposals/current?workspaceId={workspaceId}&agentKind=Strategist");
            return Json(Result<CurrentApprovedProposalDto>.Success(dto));
        });

        var result = await CreateClient(handler).GetCurrentApprovedProposalAsync(workspaceId, AgentKind.Strategist);

        result.IsSuccess.Should().BeTrue();
        result.Value.AgentKind.Should().Be(AgentKind.Strategist);
        result.Value.PayloadJson.Should().Contain("agents.strategy.v1");
    }

    /// <summary>
    /// GET lê os handoffs classificados, inclusive stale.
    /// </summary>
    [Fact]
    public async Task GetHandoffsAsync_ShouldDeserializeStaleDestination()
    {
        var workspaceId = Guid.NewGuid();
        var dto = new AgentHandoffsDto(
            workspaceId,
            [],
            [],
            [
                new AgentHandoffDestinationDto(
                    AgentKind.PaidMeta,
                    AgentHandoffUiState.Stale,
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    AgentKind.Strategist,
                    HandoffStatus.Stale,
                    DateTime.UtcNow),
            ]);
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/agents/handoffs?workspaceId={workspaceId}");
            return Json(Result<AgentHandoffsDto>.Success(dto));
        });

        var result = await CreateClient(handler).GetHandoffsAsync(workspaceId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Stale.Should().ContainSingle(item => item.DestinationKind == AgentKind.PaidMeta);
    }

    /// <summary>
    /// POST enfileira a corrida e lê o snapshot.
    /// </summary>
    [Fact]
    public async Task EnqueueAgentRunAsync_ShouldPostKindAndHash()
    {
        var workspaceId = Guid.NewGuid();
        string? body = null;
        var snapshot = new EnqueueAgentRunDto(Guid.NewGuid(), AgentRunStatus.Queued, 1);
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Post);
            request.RequestUri!.PathAndQuery.Should().Be("/api/v1/agents/runs");
            body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json(Result<EnqueueAgentRunDto>.Success(snapshot));
        });

        var result = await CreateClient(handler).EnqueueAgentRunAsync(workspaceId, AgentKind.Seo, "studio:1");

        result.IsSuccess.Should().BeTrue();
        result.Value.RunId.Should().Be(snapshot.RunId);
        using var document = JsonDocument.Parse(body!);
        document.RootElement.GetProperty("workspaceId").GetGuid().Should().Be(workspaceId);
        document.RootElement.GetProperty("agentKind").GetString().Should().Be("Seo");
        document.RootElement.GetProperty("inputHash").GetString().Should().Be("studio:1");
    }

    /// <summary>
    /// Cota estourada chega com o código estável.
    /// </summary>
    [Fact]
    public async Task EnqueueAgentRunAsync_WhenQuotaExceeded_ShouldReturnThatCode()
    {
        var handler = new TestHttpMessageHandler((_, _) =>
            Json(Result<EnqueueAgentRunDto>.Failure(AgentsErrors.QuotaExceeded), HttpStatusCode.Conflict));

        var result = await CreateClient(handler).EnqueueAgentRunAsync(Guid.NewGuid(), AgentKind.Seo, "studio:1");

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.QuotaExceeded.Code);
    }

    /// <summary>
    /// POST aprova a proposta com comentário opcional.
    /// </summary>
    [Fact]
    public async Task ApproveProposalAsync_ShouldPostComment()
    {
        var workspaceId = Guid.NewGuid();
        var proposalId = Guid.NewGuid();
        string? body = null;
        var decision = SampleDecision(proposalId, workspaceId, ProposalStatus.Approved, "segue");
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Post);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/agents/proposals/{proposalId}:approve?workspaceId={workspaceId}");
            body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json(Result<AgentProposalDecisionDto>.Success(decision));
        });

        var result = await CreateClient(handler).ApproveProposalAsync(proposalId, workspaceId, "segue");

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(ProposalStatus.Approved);
        using var document = JsonDocument.Parse(body!);
        document.RootElement.GetProperty("comment").GetString().Should().Be("segue");
    }

    /// <summary>
    /// POST recusa a proposta com comentário obrigatório.
    /// </summary>
    [Fact]
    public async Task RejectProposalAsync_ShouldPostComment()
    {
        var workspaceId = Guid.NewGuid();
        var proposalId = Guid.NewGuid();
        var decision = SampleDecision(proposalId, workspaceId, ProposalStatus.Rejected, "fora do briefing");
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/agents/proposals/{proposalId}:reject?workspaceId={workspaceId}");
            return Json(Result<AgentProposalDecisionDto>.Success(decision));
        });

        var result = await CreateClient(handler).RejectProposalAsync(proposalId, workspaceId, "fora do briefing");

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(ProposalStatus.Rejected);
    }

    /// <summary>
    /// Workspace vazio nas leituras e escritas novas falha antes da rede.
    /// </summary>
    [Fact]
    public async Task StudioCalls_WhenWorkspaceIsEmpty_ShouldFailBeforeHttp()
    {
        var called = false;
        var handler = new TestHttpMessageHandler((_, _) =>
        {
            called = true;
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var client = CreateClient(handler);

        var runs = await client.ListAgentRunsAsync(Guid.Empty);
        var run = await client.GetAgentRunAsync(Guid.NewGuid(), Guid.Empty);
        var proposals = await client.ListPendingProposalsAsync(Guid.Empty);
        var handoffs = await client.GetHandoffsAsync(Guid.Empty);
        var enqueue = await client.EnqueueAgentRunAsync(Guid.Empty, AgentKind.Seo, "studio:1");
        var approve = await client.ApproveProposalAsync(Guid.NewGuid(), Guid.Empty, null);
        var reject = await client.RejectProposalAsync(Guid.NewGuid(), Guid.Empty, "não");

        called.Should().BeFalse();
        runs.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        run.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        proposals.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        handoffs.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        enqueue.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        approve.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        reject.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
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
            new DossierRestrictionsDto(["garantido"], ["Concorrente A"], ["resultado em 7 dias"]),
            []);

    private static AgentRunDto SampleRun(Guid workspaceId) =>
        new(
            Guid.Parse("3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910"),
            workspaceId,
            AgentKind.Seo,
            AgentRunStatus.Queued,
            1,
            null,
            null,
            "abc123",
            $"{workspaceId:D}:Seo:abc123",
            Guid.Parse("9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d"),
            new DateTime(2026, 12, 20, 20, 0, 0, DateTimeKind.Utc),
            null);

    private static PendingAgentProposalDto SamplePending(Guid workspaceId) =>
        new(
            Guid.Parse("a1b2c3d4-e5f6-4789-abcd-ef0123456789"),
            workspaceId,
            AgentKind.Seo,
            Guid.Parse("3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910"),
            1,
            ProposalStatus.PendingApproval,
            """{"schema":"agents.fake.v1"}""");

    private static AgentProposalDecisionDto SampleDecision(
        Guid proposalId,
        Guid workspaceId,
        ProposalStatus status,
        string comment) =>
        new(
            proposalId,
            workspaceId,
            AgentKind.Seo,
            Guid.NewGuid(),
            1,
            status,
            Guid.Parse("11111111-2222-3333-4444-555555555555"),
            new DateTime(2026, 12, 20, 21, 0, 0, DateTimeKind.Utc),
            comment);
}
