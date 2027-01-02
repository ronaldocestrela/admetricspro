using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BuildingBlocks.Domain.Primitives;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Options;
using SocialPublishing.Application.Planning.Videos;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Infrastructure.Ai;

/// <summary>
/// Adaptador HTTP para geração de vídeos via Gemini Interactions API (Omni Flash).
/// </summary>
public sealed class HttpGeminiOmniVideoGenerator : ISocialVideoGenerator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _httpClient;
    private readonly SocialVideoAiOptions _options;
    private readonly ILogger<HttpGeminiOmniVideoGenerator> _logger;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="HttpGeminiOmniVideoGenerator"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP nomeado.</param>
    /// <param name="options">Opções do provedor de vídeo.</param>
    /// <param name="logger">Logger estruturado para falhas de parse da resposta.</param>
    public HttpGeminiOmniVideoGenerator(
        HttpClient httpClient,
        IOptions<SocialVideoAiOptions> options,
        ILogger<HttpGeminiOmniVideoGenerator>? logger = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? NullLogger<HttpGeminiOmniVideoGenerator>.Instance;
    }

    /// <inheritdoc />
    public async Task<Result<GeneratedSocialVideo>> GenerateAsync(
        VideoBrief brief,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(brief);

        if (string.IsNullOrWhiteSpace(_options.BaseUrl) ||
            string.IsNullOrWhiteSpace(_options.Model) ||
            string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            return Result<GeneratedSocialVideo>.Failure(SocialErrors.VideoAiConfigurationMissing);
        }

        var payload = new InteractionRequest
        {
            Model = _options.Model,
            Input = brief.HasLogoReference
                ? new object[]
                {
                    new InteractionInputText { Text = brief.ToPromptText() },
                    new InteractionInputImage
                    {
                        Data = Convert.ToBase64String(brief.LogoReferenceContent!),
                        MimeType = brief.LogoReferenceMimeType!,
                    },
                }
                : brief.ToPromptText(),
            ResponseFormat = new InteractionResponseFormat
            {
                Type = "video",
                AspectRatio = brief.AspectRatio,
                Duration = $"{brief.DurationSeconds}s",
                Resolution = string.IsNullOrWhiteSpace(_options.Resolution) ? "1080p" : _options.Resolution,
                Delivery = "uri",
            },
        };

        var path = $"v1beta/interactions?key={Uri.EscapeDataString(_options.ApiKey)}";
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(payload, options: JsonOptions),
        };

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var transient = MapTransient(response.StatusCode);
            if (transient is not null)
            {
                return Result<GeneratedSocialVideo>.Failure(transient);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result<GeneratedSocialVideo>.Failure(SocialErrors.VideoGenerationFailed);
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var extracted = ExtractVideo(json);
            if (extracted.IsFailure)
            {
                LogUnrecognizedInteractionShape(json);
                return Result<GeneratedSocialVideo>.Failure(extracted.Error);
            }

            if (extracted.Value.InlineBytes is { Length: > 0 } inline)
            {
                return Result<GeneratedSocialVideo>.Success(
                    new GeneratedSocialVideo(inline, OrganicMediaMimeTypes.Mp4));
            }

            if (string.IsNullOrWhiteSpace(extracted.Value.FileUri))
            {
                return Result<GeneratedSocialVideo>.Failure(SocialErrors.VideoGenerationFailed);
            }

            var downloaded = await DownloadUriAsync(extracted.Value.FileUri, cancellationToken);
            if (downloaded.IsFailure)
            {
                return Result<GeneratedSocialVideo>.Failure(downloaded.Error);
            }

            return Result<GeneratedSocialVideo>.Success(
                new GeneratedSocialVideo(downloaded.Value, OrganicMediaMimeTypes.Mp4));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result<GeneratedSocialVideo>.Failure(SocialErrors.VideoProviderTransient);
        }
        catch (HttpRequestException)
        {
            return Result<GeneratedSocialVideo>.Failure(SocialErrors.VideoProviderTransient);
        }
        catch (JsonException)
        {
            return Result<GeneratedSocialVideo>.Failure(SocialErrors.VideoGenerationFailed);
        }
    }

    private async Task<Result<byte[]>> DownloadUriAsync(string fileUri, CancellationToken cancellationToken)
    {
        var fileName = ExtractFileName(fileUri);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return Result<byte[]>.Failure(SocialErrors.VideoGenerationFailed);
        }

        var deadline = DateTime.UtcNow.AddSeconds(Math.Max(5, _options.TimeoutSeconds));
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var statusPath = $"v1beta/{fileName}?key={Uri.EscapeDataString(_options.ApiKey)}";
            using var statusResponse = await _httpClient.GetAsync(statusPath, cancellationToken);
            var transient = MapTransient(statusResponse.StatusCode);
            if (transient is not null)
            {
                return Result<byte[]>.Failure(transient);
            }

            if (!statusResponse.IsSuccessStatusCode)
            {
                return Result<byte[]>.Failure(SocialErrors.VideoGenerationFailed);
            }

            var statusJson = await statusResponse.Content.ReadAsStringAsync(cancellationToken);
            var state = ReadFileState(statusJson);
            if (string.Equals(state, "FAILED", StringComparison.OrdinalIgnoreCase))
            {
                return Result<byte[]>.Failure(SocialErrors.VideoGenerationFailed);
            }

            if (string.Equals(state, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            {
                var downloadPath = $"v1beta/{fileName}?alt=media&key={Uri.EscapeDataString(_options.ApiKey)}";
                using var downloadResponse = await _httpClient.GetAsync(downloadPath, cancellationToken);
                var downloadTransient = MapTransient(downloadResponse.StatusCode);
                if (downloadTransient is not null)
                {
                    return Result<byte[]>.Failure(downloadTransient);
                }

                if (!downloadResponse.IsSuccessStatusCode)
                {
                    return Result<byte[]>.Failure(SocialErrors.VideoGenerationFailed);
                }

                var bytes = await downloadResponse.Content.ReadAsByteArrayAsync(cancellationToken);
                if (bytes.Length == 0)
                {
                    return Result<byte[]>.Failure(SocialErrors.VideoGenerationFailed);
                }

                return Result<byte[]>.Success(bytes);
            }

            await Task.Delay(TimeSpan.FromMilliseconds(20), cancellationToken);
        }

        return Result<byte[]>.Failure(SocialErrors.VideoProviderTransient);
    }

    private static Result<ExtractedVideo> ExtractVideo(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (TryReadVideoPayload(root, out var fromRoot))
            {
                return Result<ExtractedVideo>.Success(fromRoot);
            }

            if (root.TryGetProperty("steps", out var steps) && steps.ValueKind == JsonValueKind.Array)
            {
                ExtractedVideo? last = null;
                foreach (var step in steps.EnumerateArray())
                {
                    if (TryReadVideoFromStep(step, out var fromStep))
                    {
                        last = fromStep;
                    }
                }

                if (last is not null)
                {
                    return Result<ExtractedVideo>.Success(last);
                }
            }

            return Result<ExtractedVideo>.Failure(SocialErrors.VideoGenerationFailed);
        }
        catch (FormatException)
        {
            return Result<ExtractedVideo>.Failure(SocialErrors.VideoGenerationFailed);
        }
        catch (JsonException)
        {
            return Result<ExtractedVideo>.Failure(SocialErrors.VideoGenerationFailed);
        }
    }

    private static bool TryReadVideoFromStep(JsonElement step, out ExtractedVideo video)
    {
        video = default!;
        if (step.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in content.EnumerateArray())
            {
                if (TryReadVideoPayload(item, out video))
                {
                    return true;
                }
            }
        }

        return TryReadVideoPayload(step, out video);
    }

    private static bool TryReadVideoPayload(JsonElement element, out ExtractedVideo video)
    {
        video = default!;
        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (element.TryGetProperty("type", out var type)
            && type.ValueKind == JsonValueKind.String
            && !string.Equals(type.GetString(), "video", StringComparison.OrdinalIgnoreCase)
            && !element.TryGetProperty("output_video", out _))
        {
            if (!element.TryGetProperty("data", out _) && !element.TryGetProperty("uri", out _))
            {
                return false;
            }
        }

        if (element.TryGetProperty("output_video", out var outputVideo)
            && TryReadVideoPayload(outputVideo, out video))
        {
            return true;
        }

        byte[]? bytes = null;
        if (element.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.String)
        {
            var raw = data.GetString();
            if (!string.IsNullOrWhiteSpace(raw))
            {
                bytes = Convert.FromBase64String(raw);
            }
        }

        string? uri = null;
        if (element.TryGetProperty("uri", out var uriElement) && uriElement.ValueKind == JsonValueKind.String)
        {
            uri = uriElement.GetString();
        }

        if ((bytes is null || bytes.Length == 0) && string.IsNullOrWhiteSpace(uri))
        {
            return false;
        }

        video = new ExtractedVideo(bytes, uri);
        return true;
    }

    private static string? ExtractFileName(string fileUri)
    {
        if (string.IsNullOrWhiteSpace(fileUri))
        {
            return null;
        }

        var trimmed = fileUri.Trim();
        var filesIndex = trimmed.IndexOf("files/", StringComparison.OrdinalIgnoreCase);
        if (filesIndex >= 0)
        {
            var name = trimmed[filesIndex..];
            var query = name.IndexOf('?', StringComparison.Ordinal);
            return query >= 0 ? name[..query] : name;
        }

        return trimmed.StartsWith("files/", StringComparison.OrdinalIgnoreCase) ? trimmed : $"files/{trimmed}";
    }

    private static string? ReadFileState(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("state", out var state) && state.ValueKind == JsonValueKind.String)
        {
            return state.GetString();
        }

        if (doc.RootElement.TryGetProperty("state", out state)
            && state.ValueKind == JsonValueKind.Object
            && state.TryGetProperty("name", out var name))
        {
            return name.GetString();
        }

        return null;
    }

    private static Error? MapTransient(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.TooManyRequests
            or HttpStatusCode.InternalServerError
            or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout
            ? SocialErrors.VideoProviderTransient
            : null;

    private void LogUnrecognizedInteractionShape(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var status = doc.RootElement.TryGetProperty("status", out var statusEl)
                ? statusEl.GetString()
                : null;
            _logger.LogWarning("Resposta de vídeo Gemini sem payload reconhecível. Status={Status}", status);
        }
        catch (JsonException)
        {
            _logger.LogWarning("Resposta de vídeo Gemini não é JSON válido.");
        }
    }

    private sealed record ExtractedVideo(byte[]? InlineBytes, string? FileUri);

    private sealed class InteractionRequest
    {
        public string Model { get; set; } = string.Empty;

        public object Input { get; set; } = string.Empty;

        public InteractionResponseFormat ResponseFormat { get; set; } = new();
    }

    private sealed class InteractionInputText
    {
        public string Type { get; set; } = "text";

        public string Text { get; set; } = string.Empty;
    }

    private sealed class InteractionInputImage
    {
        public string Type { get; set; } = "image";

        public string Data { get; set; } = string.Empty;

        public string MimeType { get; set; } = string.Empty;
    }

    private sealed class InteractionResponseFormat
    {
        public string Type { get; set; } = "video";

        public string AspectRatio { get; set; } = "9:16";

        public string Duration { get; set; } = "15s";

        public string Resolution { get; set; } = "1080p";

        public string Delivery { get; set; } = "uri";
    }
}
