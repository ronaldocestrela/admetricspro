using System.Net;
using System.Text.Json;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using NSubstitute;
using System.Globalization;
using SocialPublishing.Application.Brand.DTOs;
using SocialPublishing.Application.Connections.Commands.CompleteOrganicAuthorization;
using SocialPublishing.Application.Connections.DTOs;
using SocialPublishing.Application.Connections.Queries.StartOrganicAuthorization;
using SocialPublishing.Application.Planning.DTOs;
using SocialPublishing.Application.Posts.DTOs;
using SocialPublishing.Application.Traction.DTOs;
using SocialPublishing.Domain.Traction;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;
using UnitTests.Frontend.Common;
using WebApp.Services.Social;
using WebApp.State;
using Xunit;
using AgentRunDto = Agents.Application.Runs.DTOs.AgentRunDto;
using AgentKind = Agents.Domain.Runs.AgentKind;
using AgentRunStatus = Agents.Domain.Runs.AgentRunStatus;

namespace UnitTests.Frontend.Services;

/// <summary>
/// Testes unitários do cliente HTTP <see cref="SocialPublishingClient"/>.
/// </summary>
public sealed class SocialPublishingClientTests
{
    private readonly ITenantStateProvider _tenantStateProvider = Substitute.For<ITenantStateProvider>();
    private readonly ITenantSessionStateProvider _sessionStateProvider = Substitute.For<ITenantSessionStateProvider>();
    private readonly Guid _tenantId = Guid.NewGuid();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Configura tenant mockado para os testes.
    /// </summary>
    public SocialPublishingClientTests()
    {
        _tenantStateProvider.CurrentTenant.Returns(new TenantState(_tenantId, "Tenant", "tenant", null, TenantBranding.Default));
    }

    /// <summary>
    /// ListConnectionsAsync envia X-Tenant-Id e usa rota versionada com envelope Result.
    /// </summary>
    [Fact]
    public async Task ListConnectionsAsync_ShouldSendTenantHeaderAndDeserializeResult()
    {
        var workspaceId = Guid.NewGuid();
        var dto = new OrganicConnectionSummaryDto(
            Guid.NewGuid(),
            workspaceId,
            OrganicPlatform.Instagram,
            "Marca",
            "ig-1",
            OrganicConnectionStatus.Active,
            DateTime.UtcNow.AddDays(3));

        string? capturedTenantHeader = null;
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/social/connections?workspaceId={workspaceId}");
            request.Headers.TryGetValues("X-Tenant-Id", out var values).Should().BeTrue();
            capturedTenantHeader = values!.First();

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(Result<IReadOnlyList<OrganicConnectionSummaryDto>>.Success(new[] { dto }), JsonOptions))
            };
        });

        var client = new SocialPublishingClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") }, _tenantStateProvider, _sessionStateProvider, NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>());
        var result = await client.ListConnectionsAsync(workspaceId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        capturedTenantHeader.Should().Be(_tenantId.ToString());
    }

    /// <summary>
    /// StartAuthorizationAsync envia POST na rota authorize versionada.
    /// </summary>
    [Fact]
    public async Task StartAuthorizationAsync_ShouldPostVersionedAuthorizeRoute()
    {
        var workspaceId = Guid.NewGuid();
        var responsePayload = Result<StartOrganicAuthorizationResponse>.Success(
            new StartOrganicAuthorizationResponse("https://facebook.com/oauth", "state-token", DateTime.UtcNow.AddMinutes(15)));

        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Post);
            request.RequestUri!.AbsolutePath.Should().Be("/api/v1/social/connections/authorize");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(responsePayload, JsonOptions))
            };
        });

        var client = new SocialPublishingClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") }, _tenantStateProvider, _sessionStateProvider, NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>());
        var result = await client.StartAuthorizationAsync(workspaceId, OrganicPlatform.TikTok, "https://app.test/social/connections");

        result.IsSuccess.Should().BeTrue();
        result.Value.AuthorizationUrl.Should().Contain("facebook.com/oauth");
    }

    /// <summary>
    /// ListPostsAsync envia X-Tenant-Id e consulta GET versionada com intervalo UTC.
    /// </summary>
    [Fact]
    public async Task ListPostsAsync_ShouldSendTenantHeaderAndVersionedQuery()
    {
        var workspaceId = Guid.NewGuid();
        var fromUtc = new DateTime(2026, 11, 1, 3, 0, 0, DateTimeKind.Utc);
        var toUtc = new DateTime(2026, 12, 1, 2, 59, 59, DateTimeKind.Utc);
        var dto = new OrganicPostDto(
            Guid.NewGuid(),
            workspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Legenda",
            fromUtc.AddDays(1),
            OrganicPostStatus.Scheduled);

        string? capturedTenantHeader = null;
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri!.PathAndQuery.Should().Contain($"/api/v1/social/posts?workspaceId={workspaceId}");
            request.RequestUri.PathAndQuery.Should().Contain($"from={Uri.EscapeDataString(fromUtc.ToString("O", CultureInfo.InvariantCulture))}");
            request.RequestUri.PathAndQuery.Should().Contain($"to={Uri.EscapeDataString(toUtc.ToString("O", CultureInfo.InvariantCulture))}");
            request.Headers.TryGetValues("X-Tenant-Id", out var values).Should().BeTrue();
            capturedTenantHeader = values!.First();

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(Result<IReadOnlyList<OrganicPostDto>>.Success(new[] { dto }), JsonOptions))
            };
        });

        var client = new SocialPublishingClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") }, _tenantStateProvider, _sessionStateProvider, NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>());
        var result = await client.ListPostsAsync(workspaceId, fromUtc, toUtc);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        capturedTenantHeader.Should().Be(_tenantId.ToString());
    }

    /// <summary>
    /// RescheduleAsync envia POST na rota :reschedule com corpo scheduledAtUtc.
    /// </summary>
    [Fact]
    public async Task RescheduleAsync_ShouldPostVersionedRescheduleRoute()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var scheduledAtUtc = new DateTime(2026, 11, 10, 13, 0, 0, DateTimeKind.Utc);
        var dto = new OrganicPostDto(
            postId,
            workspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Sale,
            "Legenda",
            scheduledAtUtc,
            OrganicPostStatus.Scheduled);

        string? requestBody = null;
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Post);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/social/posts/{postId}:reschedule?workspaceId={workspaceId}");
            requestBody = request.Content is null ? null : request.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(Result<OrganicPostDto>.Success(dto), JsonOptions))
            };
        });

        var client = new SocialPublishingClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") }, _tenantStateProvider, _sessionStateProvider, NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>());
        var result = await client.RescheduleAsync(workspaceId, postId, scheduledAtUtc);

        result.IsSuccess.Should().BeTrue();
        requestBody.Should().NotBeNull();
        requestBody.Should().Contain("scheduledAtUtc");
        requestBody.Should().Contain("2026-11-10T13:00:00");
    }

    /// <summary>
    /// SubmitForApprovalAsync envia POST na rota :submit sem corpo.
    /// </summary>
    [Fact]
    public async Task SubmitForApprovalAsync_ShouldPostVersionedSubmitRoute()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var dto = new OrganicPostDto(
            postId,
            workspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Sale,
            "Legenda",
            new DateTime(2026, 11, 10, 13, 0, 0, DateTimeKind.Utc),
            OrganicPostStatus.PendingApproval);

        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Post);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/social/posts/{postId}:submit?workspaceId={workspaceId}");
            request.Content.Should().BeNull();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(Result<OrganicPostDto>.Success(dto), JsonOptions))
            };
        });

        var client = new SocialPublishingClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") }, _tenantStateProvider, _sessionStateProvider, NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>());
        var result = await client.SubmitForApprovalAsync(workspaceId, postId);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(OrganicPostStatus.PendingApproval);
    }

    /// <summary>
    /// ApprovePostAsync envia POST na rota :approve sem corpo.
    /// </summary>
    [Fact]
    public async Task ApprovePostAsync_ShouldPostVersionedApproveRoute()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var dto = new OrganicPostDto(
            postId,
            workspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Sale,
            "Legenda",
            new DateTime(2026, 11, 10, 13, 0, 0, DateTimeKind.Utc),
            OrganicPostStatus.Approved);

        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Post);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/social/posts/{postId}:approve?workspaceId={workspaceId}");
            request.Content.Should().BeNull();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(Result<OrganicPostDto>.Success(dto), JsonOptions))
            };
        });

        var client = new SocialPublishingClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") }, _tenantStateProvider, _sessionStateProvider, NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>());
        var result = await client.ApprovePostAsync(workspaceId, postId);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(OrganicPostStatus.Approved);
    }

    /// <summary>
    /// SchedulePostAsync envia POST na rota :schedule sem corpo.
    /// </summary>
    [Fact]
    public async Task SchedulePostAsync_ShouldPostVersionedScheduleRoute()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var scheduledAtUtc = new DateTime(2026, 11, 10, 13, 0, 0, DateTimeKind.Utc);
        var dto = new OrganicPostDto(
            postId,
            workspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Sale,
            "Legenda",
            scheduledAtUtc,
            OrganicPostStatus.Scheduled);

        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Post);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/social/posts/{postId}:schedule?workspaceId={workspaceId}");
            request.Content.Should().BeNull();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(Result<OrganicPostDto>.Success(dto), JsonOptions))
            };
        });

        var client = new SocialPublishingClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") }, _tenantStateProvider, _sessionStateProvider, NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>());
        var result = await client.SchedulePostAsync(workspaceId, postId);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(OrganicPostStatus.Scheduled);
    }

    /// <summary>
    /// GetBrandVoiceAsync envia X-Tenant-Id e rota versionada.
    /// </summary>
    [Fact]
    public async Task GetBrandVoiceAsync_ShouldSendTenantHeaderAndVersionedRoute()
    {
        var workspaceId = Guid.NewGuid();
        var dto = new BrandVoiceDto(
            Guid.NewGuid(),
            workspaceId,
            "Tom",
            "Persona",
            Array.Empty<string>(),
            Array.Empty<string>(),
            EmojiPolicy.Sparingly,
            20,
            40,
            20,
            25,
            15,
            "pt-BR",
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            false,
            null,
            DateTime.UtcNow);

        string? capturedTenantHeader = null;
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri!.AbsolutePath.Should().Be($"/api/v1/social/brand-voice/{workspaceId}");
            request.Headers.TryGetValues("X-Tenant-Id", out var values).Should().BeTrue();
            capturedTenantHeader = values!.First();

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(Result<BrandVoiceDto>.Success(dto), JsonOptions)),
            };
        });

        var client = new SocialPublishingClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") }, _tenantStateProvider, _sessionStateProvider, NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>());
        var result = await client.GetBrandVoiceAsync(workspaceId);

        result.IsSuccess.Should().BeTrue();
        capturedTenantHeader.Should().Be(_tenantId.ToString());
    }

    /// <summary>
    /// UpsertBrandVoiceAsync envia PUT versionado com corpo JSON.
    /// </summary>
    [Fact]
    public async Task UpsertBrandVoiceAsync_ShouldPutVersionedRouteWithBody()
    {
        var workspaceId = Guid.NewGuid();
        var dto = new BrandVoiceDto(
            Guid.NewGuid(),
            workspaceId,
            "Tom",
            "Persona",
            new[] { "https://example.com" },
            new[] { "grátis" },
            EmojiPolicy.Forbidden,
            15,
            25,
            25,
            25,
            25,
            "pt-BR",
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            false,
            null,
            DateTime.UtcNow);

        string? requestBody = null;
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Put);
            request.RequestUri!.AbsolutePath.Should().Be($"/api/v1/social/brand-voice/{workspaceId}");
            requestBody = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(Result<BrandVoiceDto>.Success(dto), JsonOptions)),
            };
        });

        var client = new SocialPublishingClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") }, _tenantStateProvider, _sessionStateProvider, NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>());
        var result = await client.UpsertBrandVoiceAsync(
            workspaceId,
            "Tom",
            "Persona",
            new[] { "https://example.com" },
            new[] { "grátis" },
            EmojiPolicy.Forbidden,
            15,
            25,
            25,
            25,
            25,
            "pt-BR");

        result.IsSuccess.Should().BeTrue();
        requestBody.Should().Contain("authorityWeight");
        requestBody.Should().Contain("\"businessSummary\"");
        requestBody.Should().Contain("forbiddenTerms");
    }

    /// <summary>
    /// GeneratePlanAsync envia POST em plans:generate com envelope Result.
    /// </summary>
    [Fact]
    public async Task GeneratePlanAsync_ShouldPostVersionedGenerateRoute()
    {
        var workspaceId = Guid.NewGuid();
        var rangeStart = new DateOnly(2026, 11, 2);
        var rangeEnd = new DateOnly(2026, 11, 6);
        var plan = new GeneratedPlanDto(Array.Empty<Guid>(), Array.Empty<FailedEditorialSlotDto>());

        string? requestBody = null;
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Post);
            request.RequestUri!.AbsolutePath.Should().Be("/api/v1/social/plans:generate");
            request.Headers.TryGetValues("X-Tenant-Id", out var tenantValues).Should().BeTrue();
            tenantValues.Should().NotBeNull();
            requestBody = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(Result<GeneratedPlanDto>.Success(plan), JsonOptions)),
            };
        });

        var client = new SocialPublishingClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") }, _tenantStateProvider, _sessionStateProvider, NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>());
        var result = await client.GeneratePlanAsync(workspaceId, rangeStart, rangeEnd, "America/Sao_Paulo", 5, 0);

        result.IsSuccess.Should().BeTrue();
        requestBody.Should().Contain("postsPerWeek");
        requestBody.Should().Contain("timeZoneId");
    }

    /// <summary>
    /// Falha de rede em GeneratePlanAsync retorna Social.NetworkError.
    /// </summary>
    [Fact]
    public async Task GeneratePlanAsync_WhenNetworkFails_ShouldReturnNetworkError()
    {
        var handler = new TestHttpMessageHandler((_, _) => throw new HttpRequestException("timeout"));
        var client = new SocialPublishingClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") }, _tenantStateProvider, _sessionStateProvider, NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>());

        var result = await client.GeneratePlanAsync(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), DateOnly.FromDateTime(DateTime.UtcNow), "America/Sao_Paulo", 3, 0);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Social.NetworkError");
    }

    /// <summary>
    /// ListBoostSuggestionsAsync usa GET versionado com workspaceId e header de tenant.
    /// </summary>
    [Fact]
    public async Task ListBoostSuggestionsAsync_ShouldGetVersionedRouteWithTenantHeader()
    {
        var workspaceId = Guid.NewGuid();
        var dto = new PaidBoostSuggestionDto(
            Guid.NewGuid(),
            Guid.NewGuid(),
            SocialPublishing.Domain.Connections.OrganicPlatform.Instagram,
            PaidBoostSuggestionStatus.Open,
            1000,
            0.04m,
            2.2m,
            DateTime.UtcNow,
            null);

        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/social/boost-suggestions?workspaceId={workspaceId}");
            request.Headers.TryGetValues("X-Tenant-Id", out var tenantValues).Should().BeTrue();
            tenantValues.Should().NotBeNull();

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(Result<IReadOnlyList<PaidBoostSuggestionDto>>.Success(new[] { dto }), JsonOptions)),
            };
        });

        var client = new SocialPublishingClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") }, _tenantStateProvider, _sessionStateProvider, NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>());
        var result = await client.ListBoostSuggestionsAsync(workspaceId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
    }

    /// <summary>
    /// AcceptBoostSuggestionAsync envia POST em :accept com workspaceId na query.
    /// </summary>
    [Fact]
    public async Task AcceptBoostSuggestionAsync_ShouldPostAcceptRoute()
    {
        var workspaceId = Guid.NewGuid();
        var suggestionId = Guid.NewGuid();
        var draftId = Guid.NewGuid();
        var dto = new PaidBoostSuggestionDto(
            suggestionId,
            Guid.NewGuid(),
            SocialPublishing.Domain.Connections.OrganicPlatform.Instagram,
            PaidBoostSuggestionStatus.Accepted,
            1000,
            0.04m,
            2.2m,
            DateTime.UtcNow,
            draftId);

        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Post);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/social/boost-suggestions/{suggestionId}:accept?workspaceId={workspaceId}");

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(Result<PaidBoostSuggestionDto>.Success(dto), JsonOptions)),
            };
        });

        var client = new SocialPublishingClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") }, _tenantStateProvider, _sessionStateProvider, NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>());
        var result = await client.AcceptBoostSuggestionAsync(workspaceId, suggestionId);

        result.IsSuccess.Should().BeTrue();
        result.Value!.PaidDraftId.Should().Be(draftId);
    }

    /// <summary>
    /// DismissBoostSuggestionAsync envia POST em :dismiss com workspaceId na query.
    /// </summary>
    [Fact]
    public async Task DismissBoostSuggestionAsync_ShouldPostDismissRoute()
    {
        var workspaceId = Guid.NewGuid();
        var suggestionId = Guid.NewGuid();
        var dto = new PaidBoostSuggestionDto(
            suggestionId,
            Guid.NewGuid(),
            SocialPublishing.Domain.Connections.OrganicPlatform.TikTok,
            PaidBoostSuggestionStatus.Dismissed,
            1000,
            0.04m,
            2.2m,
            DateTime.UtcNow,
            null);

        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Post);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/social/boost-suggestions/{suggestionId}:dismiss?workspaceId={workspaceId}");

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(Result<PaidBoostSuggestionDto>.Success(dto), JsonOptions)),
            };
        });

        var client = new SocialPublishingClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") }, _tenantStateProvider, _sessionStateProvider, NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>());
        var result = await client.DismissBoostSuggestionAsync(workspaceId, suggestionId);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(PaidBoostSuggestionStatus.Dismissed);
    }

    /// <summary>
    /// ListBoostSuggestionsAsync com workspace vazio retorna Social.WorkspaceRequired sem HTTP.
    /// </summary>
    [Fact]
    public async Task ListBoostSuggestionsAsync_WhenWorkspaceEmpty_ShouldReturnWorkspaceRequired()
    {
        var handler = new TestHttpMessageHandler((_, _) => throw new InvalidOperationException("Should not call HTTP"));
        var client = new SocialPublishingClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") }, _tenantStateProvider, _sessionStateProvider, NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>());

        var result = await client.ListBoostSuggestionsAsync(Guid.Empty);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialPublishing.Domain.SocialErrors.WorkspaceRequired.Code);
    }

    /// <summary>
    /// ListIdeaPacksAsync usa a listagem autenticada por workspace e intervalo.
    /// </summary>
    [Fact]
    public async Task ListIdeaPacksAsync_ShouldCallRangeRoute()
    {
        var workspaceId = Guid.NewGuid();
        var from = new DateOnly(2026, 11, 1);
        var to = new DateOnly(2026, 11, 30);
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri!.PathAndQuery.Should().Be(
                $"/api/v1/social/idea-packs?workspaceId={workspaceId}&from=2026-11-01&to=2026-11-30");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(
                    Result<IReadOnlyList<SocialPublishing.Application.Ideation.DTOs.ContentIdeaPackDto>>.Success(
                        Array.Empty<SocialPublishing.Application.Ideation.DTOs.ContentIdeaPackDto>()),
                    JsonOptions)),
            };
        });

        var client = new SocialPublishingClient(
            new HttpClient(handler) { BaseAddress = new Uri("https://api.test") },
            _tenantStateProvider,
            _sessionStateProvider,
            NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>());
        var result = await client.ListIdeaPacksAsync(workspaceId, from, to);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    /// <summary>
    /// GenerateIdeaPackAsync propaga Social.StrategyRequired.
    /// </summary>
    [Fact]
    public async Task GenerateIdeaPackAsync_WhenStrategyMissing_ShouldReturnStrategyRequired()
    {
        var workspaceId = Guid.NewGuid();
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Post);
            request.RequestUri!.PathAndQuery.Should().Be("/api/v1/social/idea-packs:generate");
            return new HttpResponseMessage(HttpStatusCode.UnprocessableEntity)
            {
                Content = new StringContent(JsonSerializer.Serialize(
                    Result<SocialPublishing.Application.Ideation.DTOs.IdeaPackGenerationAcceptedDto>.Failure(
                        SocialPublishing.Domain.SocialErrors.StrategyRequired),
                    JsonOptions)),
            };
        });

        var client = new SocialPublishingClient(
            new HttpClient(handler) { BaseAddress = new Uri("https://api.test") },
            _tenantStateProvider,
            _sessionStateProvider,
            NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>());
        var result = await client.GenerateIdeaPackAsync(
            workspaceId,
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            "America/Sao_Paulo",
            3);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Social.StrategyRequired");
    }

    /// <summary>
    /// GeneratePostImageAsync acompanha envelope com runId e recarrega o post.
    /// </summary>
    [Fact]
    public async Task GeneratePostImageAsync_WhenRunAccepted_ShouldPollRunAndReloadPost()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        var post = new OrganicPostDto(
            postId,
            workspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedCarousel,
            ContentPillar.Authority,
            "Carrossel",
            DateTime.UtcNow,
            OrganicPostStatus.Approved);

        var handler = new TestHttpMessageHandler((request, _) =>
        {
            if (request.Method == HttpMethod.Post)
            {
                request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/social/posts/{postId}:generate-image?workspaceId={workspaceId}");
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(JsonSerializer.Serialize(
                        Result<PostImageGenerationAcceptedDto>.Success(
                            new PostImageGenerationAcceptedDto(runId, "Queued", 1, postId)),
                        JsonOptions)),
                };
            }

            request.RequestUri!.AbsolutePath.Should().Be("/api/v1/social/posts");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(
                    Result<IReadOnlyList<OrganicPostDto>>.Success(new[] { post }),
                    JsonOptions)),
            };
        });

        var agents = Substitute.For<WebApp.Services.Agents.IAgentsClient>();
        agents.GetAgentRunAsync(runId, workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<AgentRunDto>.Success(
                new AgentRunDto(
                    runId,
                    workspaceId,
                    AgentKind.ImageGeneration,
                    AgentRunStatus.Succeeded,
                    1,
                    null,
                    null,
                    "hash",
                    "idem",
                    Guid.NewGuid(),
                    DateTime.UtcNow,
                    null))));

        var client = new SocialPublishingClient(
            new HttpClient(handler) { BaseAddress = new Uri("https://api.test") },
            _tenantStateProvider,
            _sessionStateProvider,
            NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>(),
            agents);
        var result = await client.GeneratePostImageAsync(workspaceId, postId);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Id.Should().Be(postId);
        await agents.Received(1).GetAgentRunAsync(runId, workspaceId, Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// GeneratePostVideoAsync chama :generate-video e acompanha a corrida.
    /// </summary>
    [Fact]
    public async Task GeneratePostVideoAsync_ShouldPollRunAndReloadPost()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        var post = new OrganicPostDto(
            postId,
            workspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.Reel,
            ContentPillar.Authority,
            "Reel",
            DateTime.UtcNow,
            OrganicPostStatus.Approved);

        var handler = new TestHttpMessageHandler((request, _) =>
        {
            if (request.Method == HttpMethod.Post)
            {
                request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/social/posts/{postId}:generate-video?workspaceId={workspaceId}");
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(JsonSerializer.Serialize(
                        Result<PostVideoGenerationAcceptedDto>.Success(
                            new PostVideoGenerationAcceptedDto(runId, "Queued", 1, postId)),
                        JsonOptions)),
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(
                    Result<IReadOnlyList<OrganicPostDto>>.Success(new[] { post }),
                    JsonOptions)),
            };
        });

        var agents = Substitute.For<WebApp.Services.Agents.IAgentsClient>();
        agents.GetAgentRunAsync(runId, workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<AgentRunDto>.Success(
                new AgentRunDto(
                    runId,
                    workspaceId,
                    AgentKind.VideoGeneration,
                    AgentRunStatus.Succeeded,
                    1,
                    null,
                    null,
                    "hash",
                    "idem",
                    Guid.NewGuid(),
                    DateTime.UtcNow,
                    null))));

        var client = new SocialPublishingClient(
            new HttpClient(handler) { BaseAddress = new Uri("https://api.test") },
            _tenantStateProvider,
            _sessionStateProvider,
            NSubstitute.Substitute.For<WebApp.Services.Jobs.IUserInitiatedJobClient>(),
            agents);
        var result = await client.GeneratePostVideoAsync(workspaceId, postId);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Format.Should().Be(OrganicPostFormat.Reel);
    }
}
