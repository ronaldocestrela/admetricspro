using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Messaging;
using BuildingBlocks.Domain.Primitives;
using WebApp.Services.Jobs;
using System.Globalization;
using SocialPublishing.Application.Approvals.DTOs;
using SocialPublishing.Application.Brand.DTOs;
using SocialPublishing.Application.Connections.Commands.CompleteOrganicAuthorization;
using SocialPublishing.Application.Planning.DTOs;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Application.Connections.DTOs;
using SocialPublishing.Application.Connections.Queries.StartOrganicAuthorization;
using SocialPublishing.Application.Ideation;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Application.Posts.DTOs;
using SocialPublishing.Application.Traction.DTOs;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using Agents.Application.Runs.DTOs;
using Agents.Domain.Runs;
using WebApp.Services.Agents;
using WebApp.State;

namespace WebApp.Services.Social;

/// <summary>
/// Implementação concreta de <see cref="ISocialPublishingClient"/> consumindo a Web API versionada.
/// </summary>
public sealed class SocialPublishingClient : ISocialPublishingClient
{
    private readonly HttpClient _httpClient;
    private readonly ITenantStateProvider _tenantStateProvider;
    private readonly ITenantSessionStateProvider _session;
    private readonly IUserInitiatedJobClient _jobClient;
    private readonly IAgentsClient? _agentsClient;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Inicializa uma nova instância de <see cref="SocialPublishingClient"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP injetado.</param>
    /// <param name="tenantStateProvider">Provedor de estado do inquilino.</param>
    /// <param name="session">Sessão autenticada do circuito Blazor.</param>
    /// <param name="jobClient">Cliente para polling de jobs iniciados pelo usuário (Fase 8).</param>
    /// <param name="agentsClient">Cliente das corridas da plataforma, usado em ideação e mídia assíncrona.</param>
    public SocialPublishingClient(
        HttpClient httpClient,
        ITenantStateProvider tenantStateProvider,
        ITenantSessionStateProvider session,
        IUserInitiatedJobClient jobClient,
        IAgentsClient? agentsClient = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _tenantStateProvider = tenantStateProvider ?? throw new ArgumentNullException(nameof(tenantStateProvider));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _jobClient = jobClient ?? throw new ArgumentNullException(nameof(jobClient));
        _agentsClient = agentsClient;
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<OrganicConnectionSummaryDto>>> ListConnectionsAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<IReadOnlyList<OrganicConnectionSummaryDto>>.Failure(SocialPublishing.Domain.SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(
                HttpMethod.Get,
                $"/api/v1/social/connections?workspaceId={workspaceId}");
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<IReadOnlyList<OrganicConnectionSummaryDto>>>(JsonOptions, cancellationToken);

            return result ?? Result<IReadOnlyList<OrganicConnectionSummaryDto>>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao listar conexões orgânicas."));
        }
        catch (Exception ex)
        {
            return Result<IReadOnlyList<OrganicConnectionSummaryDto>>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao listar conexões orgânicas: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<StartOrganicAuthorizationResponse>> StartAuthorizationAsync(
        Guid workspaceId,
        OrganicPlatform platform,
        string redirectUri,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<StartOrganicAuthorizationResponse>.Failure(SocialPublishing.Domain.SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, "/api/v1/social/connections/authorize")
            {
                Content = JsonContent.Create(new { workspaceId, platform, redirectUri }, options: JsonOptions)
            };
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<StartOrganicAuthorizationResponse>>(JsonOptions, cancellationToken);

            return result ?? Result<StartOrganicAuthorizationResponse>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao iniciar autorização orgânica."));
        }
        catch (Exception ex)
        {
            return Result<StartOrganicAuthorizationResponse>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao iniciar autorização orgânica: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<CompleteOrganicAuthorizationResponse>> CompleteAuthorizationAsync(
        Guid workspaceId,
        string code,
        string state,
        string redirectUri,
        string? providerError = null,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<CompleteOrganicAuthorizationResponse>.Failure(SocialPublishing.Domain.SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, "/api/v1/social/connections/callback")
            {
                Content = JsonContent.Create(
                    new { workspaceId, code, state, redirectUri, providerError },
                    options: JsonOptions)
            };
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<CompleteOrganicAuthorizationResponse>>(JsonOptions, cancellationToken);

            return result ?? Result<CompleteOrganicAuthorizationResponse>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao concluir autorização orgânica."));
        }
        catch (Exception ex)
        {
            return Result<CompleteOrganicAuthorizationResponse>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao concluir autorização orgânica: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result> RevokeConnectionAsync(
        Guid workspaceId,
        Guid connectionId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty || connectionId == Guid.Empty)
        {
            return Result.Failure(SocialPublishing.Domain.SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(
                HttpMethod.Delete,
                $"/api/v1/social/connections/{connectionId}?workspaceId={workspaceId}");
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result>(JsonOptions, cancellationToken);

            return result ?? Result.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao revogar conexão orgânica."));
        }
        catch (Exception ex)
        {
            return Result.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao revogar conexão orgânica: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<OrganicPostDto>>> ListPostsAsync(
        Guid workspaceId,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<IReadOnlyList<OrganicPostDto>>.Failure(SocialPublishing.Domain.SocialErrors.WorkspaceRequired);
        }

        var from = DateTime.SpecifyKind(fromUtc, DateTimeKind.Utc);
        var to = DateTime.SpecifyKind(toUtc, DateTimeKind.Utc);
        var fromQuery = Uri.EscapeDataString(from.ToString("O", CultureInfo.InvariantCulture));
        var toQuery = Uri.EscapeDataString(to.ToString("O", CultureInfo.InvariantCulture));

        try
        {
            using var message = new HttpRequestMessage(
                HttpMethod.Get,
                $"/api/v1/social/posts?workspaceId={workspaceId}&from={fromQuery}&to={toQuery}");
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<IReadOnlyList<OrganicPostDto>>>(JsonOptions, cancellationToken);

            return result ?? Result<IReadOnlyList<OrganicPostDto>>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao listar posts orgânicos."));
        }
        catch (Exception ex)
        {
            return Result<IReadOnlyList<OrganicPostDto>>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao listar posts orgânicos: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<OrganicPostDto>> RescheduleAsync(
        Guid workspaceId,
        Guid postId,
        DateTime scheduledAtUtc,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<OrganicPostDto>.Failure(SocialPublishing.Domain.SocialErrors.WorkspaceRequired);
        }

        if (postId == Guid.Empty)
        {
            return Result<OrganicPostDto>.Failure(
                Error.Validation("Social.PostNotFound", "Post orgânico não encontrado."));
        }

        var utc = DateTime.SpecifyKind(scheduledAtUtc, DateTimeKind.Utc);

        try
        {
            using var message = new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/social/posts/{postId}:reschedule?workspaceId={workspaceId}")
            {
                Content = JsonContent.Create(new { scheduledAtUtc = utc }, options: JsonOptions),
            };
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<OrganicPostDto>>(JsonOptions, cancellationToken);

            return result ?? Result<OrganicPostDto>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao reagendar post orgânico."));
        }
        catch (Exception ex)
        {
            return Result<OrganicPostDto>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao reagendar post orgânico: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public Task<Result<OrganicPostDto>> SubmitForApprovalAsync(
        Guid workspaceId,
        Guid postId,
        CancellationToken cancellationToken = default) =>
        PostLifecycleMutationAsync(workspaceId, postId, $"/api/v1/social/posts/{postId}:submit?workspaceId={workspaceId}", cancellationToken);

    /// <inheritdoc />
    public async Task<Result<OrganicPostDto>> ReviseCaptionAsync(
        Guid workspaceId,
        Guid postId,
        string caption,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<OrganicPostDto>.Failure(SocialErrors.WorkspaceRequired);
        }

        if (postId == Guid.Empty)
        {
            return Result<OrganicPostDto>.Failure(
                Error.Validation("Social.PostNotFound", "Post orgânico não encontrado."));
        }

        try
        {
            using var message = new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/social/posts/{postId}:revise-caption?workspaceId={workspaceId}")
            {
                Content = JsonContent.Create(new { caption }, options: JsonOptions),
            };
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<OrganicPostDto>>(JsonOptions, cancellationToken);

            return result ?? Result<OrganicPostDto>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao revisar legenda do post orgânico."));
        }
        catch (Exception ex)
        {
            return Result<OrganicPostDto>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao revisar legenda do post orgânico: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public Task<Result<OrganicPostDto>> ApprovePostAsync(
        Guid workspaceId,
        Guid postId,
        CancellationToken cancellationToken = default) =>
        PostLifecycleMutationAsync(workspaceId, postId, $"/api/v1/social/posts/{postId}:approve?workspaceId={workspaceId}", cancellationToken);

    /// <inheritdoc />
    public Task<Result<OrganicPostDto>> SchedulePostAsync(
        Guid workspaceId,
        Guid postId,
        CancellationToken cancellationToken = default) =>
        PostLifecycleMutationAsync(workspaceId, postId, $"/api/v1/social/posts/{postId}:schedule?workspaceId={workspaceId}", cancellationToken);

    /// <inheritdoc />
    public async Task<Result<OrganicPostDto>> GeneratePostImageAsync(
        Guid workspaceId,
        Guid postId,
        string? direction = null,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<OrganicPostDto>.Failure(SocialPublishing.Domain.SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/social/posts/{postId}:generate-image?workspaceId={workspaceId}")
            {
                Content = JsonContent.Create(
                    new { direction = string.IsNullOrWhiteSpace(direction) ? null : direction.Trim() },
                    options: JsonOptions),
            };
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);
            using var envelopeDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(raw) ? "{}" : raw);
            var valueElement = envelopeDoc.RootElement.TryGetProperty("value", out var value) ? value : default;
            var hasJobId = valueElement.ValueKind == JsonValueKind.Object
                && valueElement.TryGetProperty("jobId", out var jobIdElement)
                && jobIdElement.ValueKind == JsonValueKind.String;
            var hasRunId = valueElement.ValueKind == JsonValueKind.Object
                && valueElement.TryGetProperty("runId", out var runIdElement)
                && runIdElement.ValueKind == JsonValueKind.String;

            if (hasJobId)
            {
                var jobEnvelope = JsonSerializer.Deserialize<Result<UserInitiatedJobDto>>(raw, JsonOptions);
                if (jobEnvelope is { IsSuccess: true, Value.Status: UserInitiatedJobStatus.Accepted })
                {
                    var terminal = await _jobClient.WaitForTerminalAsync(
                        workspaceId,
                        jobEnvelope.Value.JobId,
                        TimeSpan.FromSeconds(2),
                        TimeSpan.FromMinutes(10),
                        cancellationToken);

                    if (terminal.IsFailure)
                    {
                        return Result<OrganicPostDto>.Failure(terminal.Error);
                    }

                    if (terminal.Value.Status == UserInitiatedJobStatus.Failed)
                    {
                        return Result<OrganicPostDto>.Failure(
                            Error.Failure(terminal.Value.ErrorCode ?? "UserJob.Failed", terminal.Value.ErrorDescription ?? "Falha ao gerar imagem."));
                    }

                    using var doc = JsonDocument.Parse(terminal.Value.ResultJson ?? "{}");
                    var generatedPostId = doc.RootElement.GetProperty("postId").GetGuid();
                    return await ReloadPostAsync(workspaceId, generatedPostId, cancellationToken);
                }

                if (jobEnvelope is { IsFailure: true })
                {
                    return Result<OrganicPostDto>.Failure(jobEnvelope.Error);
                }
            }

            if (hasRunId)
            {
                var runEnvelope = JsonSerializer.Deserialize<Result<PostImageGenerationAcceptedDto>>(raw, JsonOptions);
                if (runEnvelope is { IsSuccess: true, Value.RunId: var imageRunId } && imageRunId != Guid.Empty)
                {
                    var waited = await WaitForAgentRunAsync(workspaceId, imageRunId, cancellationToken);
                    if (waited.IsFailure)
                    {
                        return Result<OrganicPostDto>.Failure(waited.Error);
                    }

                    return await ReloadPostAsync(workspaceId, postId, cancellationToken);
                }

                if (runEnvelope is { IsFailure: true })
                {
                    return Result<OrganicPostDto>.Failure(runEnvelope.Error);
                }
            }

            var result = JsonSerializer.Deserialize<Result<OrganicPostDto>>(raw, JsonOptions);

            return result ?? Result<OrganicPostDto>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao gerar imagem do post."));
        }
        catch (Exception ex)
        {
            return Result<OrganicPostDto>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao gerar imagem do post: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<OrganicPostMediaContentDto>> GetPostMediaContentAsync(
        Guid workspaceId,
        Guid postId,
        Guid assetId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<OrganicPostMediaContentDto>.Failure(SocialPublishing.Domain.SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(
                HttpMethod.Get,
                $"/api/v1/social/posts/{postId}/media/{assetId}?workspaceId={workspaceId}");
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<OrganicPostMediaContentDto>>(JsonOptions, cancellationToken);

            return result ?? Result<OrganicPostMediaContentDto>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao carregar a imagem do post."));
        }
        catch (Exception ex)
        {
            return Result<OrganicPostMediaContentDto>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao carregar a imagem do post: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<BrandVoiceDto>> GetBrandVoiceAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<BrandVoiceDto>.Failure(SocialPublishing.Domain.SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(
                HttpMethod.Get,
                $"/api/v1/social/brand-voice/{workspaceId}");
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<BrandVoiceDto>>(JsonOptions, cancellationToken);

            return result ?? Result<BrandVoiceDto>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao obter voz de marca."));
        }
        catch (Exception ex)
        {
            return Result<BrandVoiceDto>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao obter voz de marca: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<BrandVoiceDto>> UpsertBrandVoiceAsync(
        Guid workspaceId,
        string tone,
        string persona,
        IReadOnlyList<string> mandatoryLinks,
        IReadOnlyList<string> forbiddenTerms,
        EmojiPolicy emojiPolicy,
        int hashtagLimit,
        int authorityWeight,
        int saleWeight,
        int connectionWeight,
        int socialProofWeight,
        string languageCode,
        string? businessSummary = null,
        string? targetAudience = null,
        string? mainOffer = null,
        string? differentiators = null,
        string? primaryColor = null,
        string? secondaryColor = null,
        string? accentColor = null,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<BrandVoiceDto>.Failure(SocialPublishing.Domain.SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/social/brand-voice/{workspaceId}")
            {
                Content = JsonContent.Create(
                    new
                    {
                        tone,
                        persona,
                        mandatoryLinks,
                        forbiddenTerms,
                        emojiPolicy,
                        hashtagLimit,
                        authorityWeight,
                        saleWeight,
                        connectionWeight,
                        socialProofWeight,
                        languageCode,
                        businessSummary,
                        targetAudience,
                        mainOffer,
                        differentiators,
                        primaryColor,
                        secondaryColor,
                        accentColor,
                    },
                    options: JsonOptions),
            };
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<BrandVoiceDto>>(JsonOptions, cancellationToken);

            return result ?? Result<BrandVoiceDto>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao salvar voz de marca."));
        }
        catch (Exception ex)
        {
            return Result<BrandVoiceDto>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao salvar voz de marca: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<BrandVoiceDto>> UploadBrandVoiceLogoAsync(
        Guid workspaceId,
        string fileName,
        string contentType,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<BrandVoiceDto>.Failure(SocialPublishing.Domain.SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var multipart = new MultipartFormDataContent();
            var streamContent = new StreamContent(content);
            streamContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
            multipart.Add(streamContent, "file", fileName);

            using var message = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/social/brand-voice/{workspaceId}/logo")
            {
                Content = multipart,
            };
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<BrandVoiceDto>>(JsonOptions, cancellationToken);

            return result ?? Result<BrandVoiceDto>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao enviar logo do cliente."));
        }
        catch (Exception ex)
        {
            return Result<BrandVoiceDto>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao enviar logo do cliente: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<BrandVoiceDto>> DeleteBrandVoiceLogoAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<BrandVoiceDto>.Failure(SocialPublishing.Domain.SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/social/brand-voice/{workspaceId}/logo");
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<BrandVoiceDto>>(JsonOptions, cancellationToken);

            return result ?? Result<BrandVoiceDto>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao remover logo do cliente."));
        }
        catch (Exception ex)
        {
            return Result<BrandVoiceDto>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao remover logo do cliente: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<string>> GetBrandVoiceLogoDataUrlAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<string>.Failure(SocialPublishing.Domain.SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/social/brand-voice/{workspaceId}/logo");
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result<string>.Failure(
                    Error.Failure("Social.InvalidResponse", "Não foi possível carregar a logo do cliente."));
            }

            var mime = response.Content.Headers.ContentType?.MediaType ?? "image/png";
            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            var dataUrl = $"data:{mime};base64,{Convert.ToBase64String(bytes)}";
            return Result<string>.Success(dataUrl);
        }
        catch (Exception ex)
        {
            return Result<string>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao carregar logo do cliente: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<GeneratedPlanDto>> GeneratePlanAsync(
        Guid workspaceId,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        string timeZoneId,
        int postsPerWeek,
        int seed,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<GeneratedPlanDto>.Failure(SocialPublishing.Domain.SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, "/api/v1/social/plans:generate")
            {
                Content = JsonContent.Create(
                    new
                    {
                        workspaceId,
                        rangeStart,
                        rangeEnd,
                        timeZoneId,
                        postsPerWeek,
                        seed,
                    },
                    options: JsonOptions),
            };
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);
            var jobEnvelope = JsonSerializer.Deserialize<Result<UserInitiatedJobDto>>(raw, JsonOptions);
            if (jobEnvelope is { IsSuccess: true, Value.Status: UserInitiatedJobStatus.Accepted })
            {
                var terminal = await _jobClient.WaitForTerminalAsync(
                    workspaceId,
                    jobEnvelope.Value.JobId,
                    TimeSpan.FromSeconds(2),
                    TimeSpan.FromMinutes(15),
                    cancellationToken);

                if (terminal.IsFailure)
                {
                    return Result<GeneratedPlanDto>.Failure(terminal.Error);
                }

                if (terminal.Value.Status == UserInitiatedJobStatus.Failed)
                {
                    return Result<GeneratedPlanDto>.Failure(
                        Error.Failure(terminal.Value.ErrorCode ?? "UserJob.Failed", terminal.Value.ErrorDescription ?? "Falha ao gerar plano."));
                }

                var plan = JsonSerializer.Deserialize<GeneratedPlanDto>(terminal.Value.ResultJson ?? "{}", JsonOptions);
                return plan is null
                    ? Result<GeneratedPlanDto>.Failure(Error.Failure("Social.InvalidJobResult", "Resultado do job inválido."))
                    : Result<GeneratedPlanDto>.Success(plan);
            }

            var result = JsonSerializer.Deserialize<Result<GeneratedPlanDto>>(raw, JsonOptions);

            return result ?? Result<GeneratedPlanDto>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao gerar cronograma."));
        }
        catch (Exception ex)
        {
            return Result<GeneratedPlanDto>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao gerar cronograma: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<ApprovalLinkCreatedDto>> CreateApprovalLinkAsync(
        Guid workspaceId,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, "/api/v1/social/approval-links")
            {
                Content = JsonContent.Create(new { workspaceId, expiresAtUtc }, options: JsonOptions),
            };
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<ApprovalLinkCreatedDto>>(JsonOptions, cancellationToken);
            return result ?? Result<ApprovalLinkCreatedDto>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao emitir link de aprovação."));
        }
        catch (Exception ex)
        {
            return Result<ApprovalLinkCreatedDto>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao emitir link: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PaidBoostSuggestionDto>>> ListBoostSuggestionsAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<IReadOnlyList<PaidBoostSuggestionDto>>.Failure(SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(
                HttpMethod.Get,
                $"/api/v1/social/boost-suggestions?workspaceId={workspaceId}");
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<IReadOnlyList<PaidBoostSuggestionDto>>>(JsonOptions, cancellationToken);

            return result ?? Result<IReadOnlyList<PaidBoostSuggestionDto>>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao listar sugestões de impulsionamento."));
        }
        catch (Exception ex)
        {
            return Result<IReadOnlyList<PaidBoostSuggestionDto>>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao listar sugestões: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<PaidBoostSuggestionDto>> AcceptBoostSuggestionAsync(
        Guid workspaceId,
        Guid suggestionId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<PaidBoostSuggestionDto>.Failure(SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/social/boost-suggestions/{suggestionId}:accept?workspaceId={workspaceId}");
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<PaidBoostSuggestionDto>>(JsonOptions, cancellationToken);

            return result ?? Result<PaidBoostSuggestionDto>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao aceitar sugestão de impulsionamento."));
        }
        catch (Exception ex)
        {
            return Result<PaidBoostSuggestionDto>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao aceitar sugestão: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<PaidBoostSuggestionDto>> DismissBoostSuggestionAsync(
        Guid workspaceId,
        Guid suggestionId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<PaidBoostSuggestionDto>.Failure(SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/social/boost-suggestions/{suggestionId}:dismiss?workspaceId={workspaceId}");
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<PaidBoostSuggestionDto>>(JsonOptions, cancellationToken);

            return result ?? Result<PaidBoostSuggestionDto>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida ao dispensar sugestão de impulsionamento."));
        }
        catch (Exception ex)
        {
            return Result<PaidBoostSuggestionDto>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao dispensar sugestão: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<OrganicPostDto>> GeneratePostVideoAsync(
        Guid workspaceId,
        Guid postId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<OrganicPostDto>.Failure(SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/social/posts/{postId}:generate-video?workspaceId={workspaceId}");
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var envelope = await response.Content.ReadFromJsonAsync<Result<PostVideoGenerationAcceptedDto>>(JsonOptions, cancellationToken);
            if (envelope is null)
            {
                return Result<OrganicPostDto>.Failure(
                    Error.Failure("Social.InvalidResponse", "Resposta inválida ao gerar vídeo do post."));
            }

            if (envelope.IsFailure)
            {
                return Result<OrganicPostDto>.Failure(envelope.Error);
            }

            var waited = await WaitForAgentRunAsync(workspaceId, envelope.Value.RunId, cancellationToken);
            if (waited.IsFailure)
            {
                return Result<OrganicPostDto>.Failure(waited.Error);
            }

            return await ReloadPostAsync(workspaceId, postId, cancellationToken);
        }
        catch (Exception ex)
        {
            return Result<OrganicPostDto>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao gerar vídeo do post: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<ContentIdeaPackDto>> GenerateIdeaPackAsync(
        Guid workspaceId,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        string timeZoneId,
        int postsPerWeek,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<ContentIdeaPackDto>.Failure(SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, "/api/v1/social/idea-packs:generate")
            {
                Content = JsonContent.Create(
                    new { workspaceId, rangeStart, rangeEnd, timeZoneId, postsPerWeek },
                    options: JsonOptions),
            };
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var accepted = await response.Content.ReadFromJsonAsync<Result<IdeaPackGenerationAcceptedDto>>(JsonOptions, cancellationToken);
            if (accepted is null)
            {
                return Result<ContentIdeaPackDto>.Failure(
                    Error.Failure("Social.InvalidResponse", "Resposta inválida ao gerar o pacote de ideias."));
            }

            if (accepted.IsFailure)
            {
                return Result<ContentIdeaPackDto>.Failure(accepted.Error);
            }

            if (accepted.Value.PackId is Guid packId && packId != Guid.Empty)
            {
                return await GetIdeaPackAsync(workspaceId, packId, cancellationToken);
            }

            var waited = await WaitForAgentRunAsync(workspaceId, accepted.Value.RunId, cancellationToken);
            if (waited.IsFailure)
            {
                return Result<ContentIdeaPackDto>.Failure(waited.Error);
            }

            return await GetIdeaPackByRunAsync(workspaceId, accepted.Value.RunId, cancellationToken);
        }
        catch (Exception ex)
        {
            return Result<ContentIdeaPackDto>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação ao gerar o pacote de ideias: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<ContentIdeaPackDto>>> ListIdeaPacksAsync(
        Guid workspaceId,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default) =>
        GetSocialAsync<IReadOnlyList<ContentIdeaPackDto>>(
            workspaceId,
            $"/api/v1/social/idea-packs?workspaceId={workspaceId}&from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}",
            "Erro de comunicação ao listar pacotes de ideias.",
            cancellationToken);

    /// <inheritdoc />
    public Task<Result<ContentIdeaPackDto>> GetIdeaPackAsync(
        Guid workspaceId,
        Guid packId,
        CancellationToken cancellationToken = default) =>
        GetSocialAsync<ContentIdeaPackDto>(
            workspaceId,
            $"/api/v1/social/idea-packs/{packId}?workspaceId={workspaceId}",
            "Erro de comunicação ao ler o pacote de ideias.",
            cancellationToken);

    /// <inheritdoc />
    public Task<Result<ContentIdeaPackDto>> GetIdeaPackByRunAsync(
        Guid workspaceId,
        Guid runId,
        CancellationToken cancellationToken = default) =>
        GetSocialAsync<ContentIdeaPackDto>(
            workspaceId,
            $"/api/v1/social/idea-packs?workspaceId={workspaceId}&runId={runId}",
            "Erro de comunicação ao ler o pacote da corrida.",
            cancellationToken);

    /// <inheritdoc />
    public Task<Result<IdeaPackMutationDto>> ReviseIdeaAsync(
        Guid workspaceId,
        Guid packId,
        Guid ideaId,
        string hook,
        string angle,
        string cta,
        string? visualDirection,
        IReadOnlyList<ContentIdeaScene> scenes,
        IReadOnlyList<ContentIdeaSlide> slides,
        CancellationToken cancellationToken = default) =>
        PostSocialAsync<IdeaPackMutationDto>(
            workspaceId,
            $"/api/v1/social/idea-packs/{packId}/ideas/{ideaId}:revise?workspaceId={workspaceId}",
            new { hook, angle, cta, visualDirection, scenes, slides },
            "Erro de comunicação ao revisar a ideia.",
            cancellationToken);

    /// <inheritdoc />
    public Task<Result<IdeaPackMutationDto>> DropIdeaAsync(
        Guid workspaceId,
        Guid packId,
        Guid ideaId,
        CancellationToken cancellationToken = default) =>
        PostSocialAsync<IdeaPackMutationDto>(
            workspaceId,
            $"/api/v1/social/idea-packs/{packId}/ideas/{ideaId}:drop?workspaceId={workspaceId}",
            body: null,
            "Erro de comunicação ao dropar a ideia.",
            cancellationToken);

    /// <inheritdoc />
    public Task<Result<IdeaPackSubmittedDto>> SubmitIdeaPackAsync(
        Guid workspaceId,
        Guid packId,
        CancellationToken cancellationToken = default) =>
        PostSocialAsync<IdeaPackSubmittedDto>(
            workspaceId,
            $"/api/v1/social/idea-packs/{packId}:submit?workspaceId={workspaceId}",
            body: null,
            "Erro de comunicação ao enviar o pacote.",
            cancellationToken);

    /// <inheritdoc />
    public Task<Result<IdeaPackMutationDto>> DecideIdeaPackAsync(
        Guid workspaceId,
        Guid packId,
        IdeaPackDecision decision,
        string? comment,
        CancellationToken cancellationToken = default)
    {
        var action = decision switch
        {
            IdeaPackDecision.Approve => "approve",
            IdeaPackDecision.Reject => "reject",
            _ => "request-changes",
        };

        object? body = decision == IdeaPackDecision.Approve ? null : new { comment };
        return PostSocialAsync<IdeaPackMutationDto>(
            workspaceId,
            $"/api/v1/social/idea-packs/{packId}:{action}?workspaceId={workspaceId}",
            body,
            "Erro de comunicação ao decidir o pacote.",
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<MaterializedIdeaPackDto>> MaterializeIdeaPackAsync(
        Guid workspaceId,
        Guid packId,
        CancellationToken cancellationToken = default) =>
        PostSocialAsync<MaterializedIdeaPackDto>(
            workspaceId,
            $"/api/v1/social/idea-packs/{packId}:materialize?workspaceId={workspaceId}",
            body: null,
            "Erro de comunicação ao materializar o pacote.",
            cancellationToken);

    private async Task<Result<OrganicPostDto>> ReloadPostAsync(
        Guid workspaceId,
        Guid postId,
        CancellationToken cancellationToken)
    {
        var posts = await ListPostsAsync(workspaceId, DateTime.UtcNow.AddYears(-1), DateTime.UtcNow.AddYears(1), cancellationToken);
        if (posts.IsFailure)
        {
            return Result<OrganicPostDto>.Failure(posts.Error);
        }

        var post = posts.Value.FirstOrDefault(p => p.Id == postId);
        return post is null
            ? Result<OrganicPostDto>.Failure(Error.NotFound("Social.PostNotFound", "Post não encontrado após geração."))
            : Result<OrganicPostDto>.Success(post);
    }

    private async Task<Result<AgentRunDto>> WaitForAgentRunAsync(
        Guid workspaceId,
        Guid runId,
        CancellationToken cancellationToken)
    {
        if (_agentsClient is null)
        {
            return Result<AgentRunDto>.Failure(
                Error.Failure("Agents.ClientMissing", "Cliente de corridas da plataforma não configurado."));
        }

        var deadline = DateTime.UtcNow.AddMinutes(10);
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var snapshot = await _agentsClient.GetAgentRunAsync(runId, workspaceId, cancellationToken);
            if (snapshot.IsFailure)
            {
                return snapshot;
            }

            if (snapshot.Value.Status == AgentRunStatus.Succeeded)
            {
                return snapshot;
            }

            if (snapshot.Value.Status == AgentRunStatus.Failed)
            {
                return Result<AgentRunDto>.Failure(
                    Error.Failure(
                        snapshot.Value.FailureCode ?? "Agents.RunFailed",
                        snapshot.Value.FailureDescription ?? "A corrida da plataforma falhou."));
            }

            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
        }

        return Result<AgentRunDto>.Failure(
            Error.Failure("Agents.RunTimeout", "A corrida da plataforma não concluiu a tempo."));
    }

    private async Task<Result<T>> GetSocialAsync<T>(
        Guid workspaceId,
        string relativeUri,
        string networkError,
        CancellationToken cancellationToken)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<T>.Failure(SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Get, relativeUri);
            AppendTenantHeader(message);
            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<T>>(JsonOptions, cancellationToken);
            return result ?? Result<T>.Failure(Error.Failure("Social.InvalidResponse", "Resposta inválida da API social."));
        }
        catch (Exception ex)
        {
            return Result<T>.Failure(Error.Failure("Social.NetworkError", $"{networkError} {ex.Message}"));
        }
    }

    private async Task<Result<T>> PostSocialAsync<T>(
        Guid workspaceId,
        string relativeUri,
        object? body,
        string networkError,
        CancellationToken cancellationToken)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<T>.Failure(SocialErrors.WorkspaceRequired);
        }

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, relativeUri);
            if (body is not null)
            {
                message.Content = JsonContent.Create(body, options: JsonOptions);
            }

            AppendTenantHeader(message);
            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<T>>(JsonOptions, cancellationToken);
            return result ?? Result<T>.Failure(Error.Failure("Social.InvalidResponse", "Resposta inválida da API social."));
        }
        catch (Exception ex)
        {
            return Result<T>.Failure(Error.Failure("Social.NetworkError", $"{networkError} {ex.Message}"));
        }
    }

    private async Task<Result<OrganicPostDto>> PostLifecycleMutationAsync(
        Guid workspaceId,
        Guid postId,
        string relativeUri,
        CancellationToken cancellationToken)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<OrganicPostDto>.Failure(SocialErrors.WorkspaceRequired);
        }

        if (postId == Guid.Empty)
        {
            return Result<OrganicPostDto>.Failure(
                Error.Validation("Social.PostNotFound", "Post orgânico não encontrado."));
        }

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, relativeUri);
            AppendTenantHeader(message);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<Result<OrganicPostDto>>(JsonOptions, cancellationToken);

            return result ?? Result<OrganicPostDto>.Failure(
                Error.Failure("Social.InvalidResponse", "Resposta inválida na transição de lifecycle do post orgânico."));
        }
        catch (Exception ex)
        {
            return Result<OrganicPostDto>.Failure(
                Error.Failure("Social.NetworkError", $"Erro de comunicação na transição de lifecycle do post orgânico: {ex.Message}"));
        }
    }

    private void AppendTenantHeader(HttpRequestMessage request)
    {
        if (!string.IsNullOrWhiteSpace(_session.CurrentSession?.AccessToken))
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
                "Bearer",
                _session.CurrentSession.AccessToken);
        }

        var tenantId = _tenantStateProvider.CurrentTenant?.TenantId;
        if (tenantId.HasValue && tenantId.Value != Guid.Empty)
        {
            request.Headers.TryAddWithoutValidation("X-Tenant-Id", tenantId.Value.ToString());
        }
    }
}
