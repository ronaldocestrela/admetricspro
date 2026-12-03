using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BuildingBlocks.Domain.Primitives;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Options;
using SocialPublishing.Application.Planning.Copy;
using SocialPublishing.Domain;

namespace SocialPublishing.Infrastructure.Ai;

/// <summary>
/// Adaptador HTTP compatível com OpenAI chat completions para geração de cópia social.
/// </summary>
public sealed class HttpSocialCreativeGenerator : ISocialCreativeGenerator
{
    private const int MaxAttempts = 2;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(500);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _httpClient;
    private readonly SocialAiOptions _options;
    private readonly ILogger<HttpSocialCreativeGenerator> _logger;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="HttpSocialCreativeGenerator"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP nomeado.</param>
    /// <param name="options">Opções do provedor SocialAi.</param>
    public HttpSocialCreativeGenerator(HttpClient httpClient, IOptions<SocialAiOptions> options)
        : this(httpClient, options, NullLogger<HttpSocialCreativeGenerator>.Instance)
    {
    }

    /// <summary>
    /// Inicializa uma nova instância de <see cref="HttpSocialCreativeGenerator"/> com log estruturado.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP nomeado.</param>
    /// <param name="options">Opções do provedor SocialAi.</param>
    /// <param name="logger">Logger para falhas de transporte e parse.</param>
    public HttpSocialCreativeGenerator(
        HttpClient httpClient,
        IOptions<SocialAiOptions> options,
        ILogger<HttpSocialCreativeGenerator> logger)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public async Task<Result<GeneratedCopyDraft>> GenerateAsync(CopyBrief brief, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.BaseUrl) ||
            string.IsNullOrWhiteSpace(_options.Model) ||
            string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            return Result<GeneratedCopyDraft>.Failure(SocialErrors.AiConfigurationMissing);
        }

        var systemPrompt =
            "Você gera legendas orgânicas para redes sociais. Responda APENAS com JSON válido no formato: " +
            "{\"caption\":\"...\",\"hashtags\":{\"brand\":[],\"niche\":[],\"reach\":[]}}. " +
            "Não inclua markdown nem texto fora do JSON.";

        var userPrompt = brief.ToPromptText() +
                         "\nGere caption e hashtags respeitando teto de legenda, teto de hashtags, termos proibidos e instrução de formato. " +
                         "Use o contexto de negócio e as cores da identidade visual somente quando presentes no brief; não invente oferta, público-alvo ou paleta ausentes.";

        var payload = new ChatCompletionRequest
        {
            Model = _options.Model,
            Temperature = _options.Temperature,
            MaxTokens = _options.MaxTokens,
            ResponseFormat = new ResponseFormatPayload("json_object"),
            Messages =
            [
                new ChatMessage("system", systemPrompt),
                new ChatMessage("user", userPrompt),
            ],
        };

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var attemptResult = await SendCompletionAttemptAsync(payload, attempt, cancellationToken);
            if (attemptResult.Draft is not null)
            {
                return Result<GeneratedCopyDraft>.Success(attemptResult.Draft);
            }

            if (!attemptResult.ShouldRetry || attempt == MaxAttempts)
            {
                return Result<GeneratedCopyDraft>.Failure(SocialErrors.CopyGenerationFailed);
            }

            await Task.Delay(RetryDelay, cancellationToken);
        }

        return Result<GeneratedCopyDraft>.Failure(SocialErrors.CopyGenerationFailed);
    }

    private async Task<CompletionAttemptResult> SendCompletionAttemptAsync(
        ChatCompletionRequest payload,
        int attempt,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = JsonContent.Create(payload, options: JsonOptions),
        };

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Social copy generation HTTP {StatusCode} on attempt {Attempt}",
                    (int)response.StatusCode,
                    attempt);

                var shouldRetry = IsRetriableStatusCode(response.StatusCode);
                return CompletionAttemptResult.Failure(shouldRetry);
            }

            var envelope = await response.Content.ReadFromJsonAsync<ChatCompletionResponse>(JsonOptions, cancellationToken);
            var choice = envelope?.Choices?.FirstOrDefault();
            var content = choice?.Message?.Content;
            if (string.IsNullOrWhiteSpace(content))
            {
                _logger.LogWarning("Social copy generation empty content on attempt {Attempt}", attempt);
                return CompletionAttemptResult.Failure(shouldRetry: true);
            }

            if (string.Equals(choice?.FinishReason, "length", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Social copy generation truncated (finish_reason=length) on attempt {Attempt}", attempt);
                return CompletionAttemptResult.Failure(shouldRetry: true);
            }

            var json = ExtractJsonObject(content);
            var parsed = JsonSerializer.Deserialize<ModelCopyPayload>(json, JsonOptions);
            if (parsed is null || string.IsNullOrWhiteSpace(parsed.Caption) || parsed.Hashtags is null)
            {
                _logger.LogWarning("Social copy generation invalid JSON payload on attempt {Attempt}", attempt);
                return CompletionAttemptResult.Failure(shouldRetry: true);
            }

            var draft = new GeneratedCopyDraft(
                parsed.Caption,
                parsed.Hashtags.Brand ?? [],
                parsed.Hashtags.Niche ?? [],
                parsed.Hashtags.Reach ?? []);

            return CompletionAttemptResult.Success(draft);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Social copy generation timed out on attempt {Attempt}", attempt);
            return CompletionAttemptResult.Failure(shouldRetry: true);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Social copy generation transport error on attempt {Attempt}", attempt);
            return CompletionAttemptResult.Failure(shouldRetry: true);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Social copy generation JSON parse error on attempt {Attempt}", attempt);
            return CompletionAttemptResult.Failure(shouldRetry: true);
        }
    }

    private static bool IsRetriableStatusCode(HttpStatusCode statusCode) =>
        statusCode == HttpStatusCode.TooManyRequests || (int)statusCode >= 500;

    internal static string ExtractJsonObject(string content)
    {
        var stripped = StripMarkdownFence(content);
        var start = stripped.IndexOf('{');
        var end = stripped.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            return stripped;
        }

        return stripped[start..(end + 1)];
    }

    private static string StripMarkdownFence(string content)
    {
        var trimmed = content.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            return trimmed;
        }

        var lines = trimmed.Split('\n');
        if (lines.Length < 2)
        {
            return trimmed;
        }

        var inner = lines.Skip(1);
        if (inner.LastOrDefault()?.Trim() == "```")
        {
            inner = inner.SkipLast(1);
        }

        return string.Join('\n', inner).Trim();
    }

    private sealed record CompletionAttemptResult(GeneratedCopyDraft? Draft, bool ShouldRetry)
    {
        public static CompletionAttemptResult Success(GeneratedCopyDraft draft) => new(draft, false);

        public static CompletionAttemptResult Failure(bool shouldRetry) => new(null, shouldRetry);
    }

    private sealed class ChatCompletionRequest
    {
        public string Model { get; set; } = string.Empty;

        public double Temperature { get; set; }

        public int MaxTokens { get; set; }

        public ResponseFormatPayload? ResponseFormat { get; set; }

        public IReadOnlyList<ChatMessage> Messages { get; set; } = [];
    }

    private sealed record ResponseFormatPayload(string Type);

    private sealed record ChatMessage(string Role, string Content);

    private sealed class ChatCompletionResponse
    {
        public IReadOnlyList<ChatChoice>? Choices { get; set; }
    }

    private sealed class ChatChoice
    {
        public ChatChoiceMessage? Message { get; set; }

        public string? FinishReason { get; set; }
    }

    private sealed class ChatChoiceMessage
    {
        public string? Content { get; set; }
    }

    private sealed class ModelCopyPayload
    {
        public string? Caption { get; set; }

        public ModelHashtagPayload? Hashtags { get; set; }
    }

    private sealed class ModelHashtagPayload
    {
        public IReadOnlyList<string>? Brand { get; set; }

        public IReadOnlyList<string>? Niche { get; set; }

        public IReadOnlyList<string>? Reach { get; set; }
    }
}