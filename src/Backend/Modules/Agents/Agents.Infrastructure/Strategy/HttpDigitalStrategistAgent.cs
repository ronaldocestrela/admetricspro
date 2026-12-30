using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Agents.Application.Strategy;
using Agents.Domain;
using BuildingBlocks.Domain.Primitives;
using Microsoft.Extensions.Options;

namespace Agents.Infrastructure.Strategy;

/// <summary>
/// Adaptador HTTP do estrategista via chat completions compatível com OpenAI.
/// </summary>
public sealed class HttpDigitalStrategistAgent : IDigitalStrategistAgent
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static readonly JsonSerializerOptions RequestJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _httpClient;
    private readonly StrategistAiOptions _options;

    /// <summary>
    /// Inicializa o adaptador com o cliente HTTP e as opções SiteAi do estrategista.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP tipado.</param>
    /// <param name="options">URL, modelo e chave. A chave não entra em log.</param>
    public HttpDigitalStrategistAgent(HttpClient httpClient, IOptions<StrategistAiOptions> options)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value ?? new StrategistAiOptions();
    }

    /// <inheritdoc />
    public async Task<Result<DigitalStrategistDraft>> GenerateAsync(
        StrategyInputPackage package,
        string? correctionHint,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(package);

        if (string.IsNullOrWhiteSpace(_options.BaseUrl)
            || string.IsNullOrWhiteSpace(_options.Model)
            || string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            return Result<DigitalStrategistDraft>.Failure(StrategyErrors.ProviderUnavailable);
        }

        var maxTokens = _options.MaxTokens >= 4000 ? _options.MaxTokens : 4000;
        var payload = new ChatCompletionRequest
        {
            Model = _options.Model,
            Temperature = _options.Temperature,
            MaxTokens = maxTokens,
            ResponseFormat = new ResponseFormatPayload("json_object"),
            Messages =
            [
                new ChatMessage(
                    "system",
                    "Você redige a estratégia digital de aquisição de leads no schema agents.strategy.v1. " +
                    "Responda APENAS com JSON válido. Não invente número de métrica. " +
                    "Baseline fica nulo quando o pacote não traz métrica. Não inclua markdown."),
                new ChatMessage("user", BuildUserPrompt(package, correctionHint)),
            ],
        };

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = JsonContent.Create(payload, options: RequestJsonOptions),
        };
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);

        try
        {
            using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
            if (response.StatusCode == HttpStatusCode.TooManyRequests
                || (int)response.StatusCode >= 500)
            {
                return Result<DigitalStrategistDraft>.Failure(StrategyErrors.ProviderTransient);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result<DigitalStrategistDraft>.Failure(StrategyErrors.ProviderUnavailable);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (!TryReadContent(document.RootElement, out var content, out var tokens))
            {
                return Result<DigitalStrategistDraft>.Failure(StrategyErrors.ProviderUnavailable);
            }

            var json = ExtractJsonObject(content);
            return Result<DigitalStrategistDraft>.Success(new DigitalStrategistDraft(json, tokens));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result<DigitalStrategistDraft>.Failure(StrategyErrors.ProviderTransient);
        }
        catch (HttpRequestException)
        {
            return Result<DigitalStrategistDraft>.Failure(StrategyErrors.ProviderTransient);
        }
        catch (JsonException)
        {
            return Result<DigitalStrategistDraft>.Failure(StrategyErrors.ProviderUnavailable);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result<DigitalStrategistDraft>.Failure(StrategyErrors.ProviderTransient);
        }
    }

    private static string BuildUserPrompt(StrategyInputPackage package, string? correctionHint)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Monte a estratégia somente com o pacote abaixo. Métrica ausente é lacuna, nunca zero.");
        builder.AppendLine(JsonSerializer.Serialize(package, JsonOptions));
        if (!string.IsNullOrWhiteSpace(correctionHint))
        {
            builder.Append("Corrija o documento. O gate recusou com: ").AppendLine(correctionHint);
        }

        return builder.ToString();
    }

    private static bool TryReadContent(JsonElement root, out string content, out int tokens)
    {
        content = string.Empty;
        tokens = 0;
        if (root.TryGetProperty("usage", out var usage)
            && usage.TryGetProperty("total_tokens", out var total)
            && total.TryGetInt32(out var parsedTokens)
            && parsedTokens > 0)
        {
            tokens = parsedTokens;
        }

        if (!root.TryGetProperty("choices", out var choices) || choices.GetArrayLength() == 0)
        {
            return false;
        }

        var message = choices[0].TryGetProperty("message", out var messageElement) ? messageElement : default;
        if (message.ValueKind != JsonValueKind.Object
            || !message.TryGetProperty("content", out var contentElement)
            || contentElement.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        content = contentElement.GetString() ?? string.Empty;
        return !string.IsNullOrWhiteSpace(content);
    }

    private static string ExtractJsonObject(string content)
    {
        var stripped = content.Trim();
        if (stripped.StartsWith("```", StringComparison.Ordinal))
        {
            var firstBreak = stripped.IndexOf('\n');
            if (firstBreak >= 0)
            {
                stripped = stripped[(firstBreak + 1)..] ;
            }

            var fence = stripped.LastIndexOf("```", StringComparison.Ordinal);
            if (fence >= 0)
            {
                stripped = stripped[..fence];
            }
        }

        var start = stripped.IndexOf('{');
        var end = stripped.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            return stripped;
        }

        return stripped[start..(end + 1)];
    }

    /// <summary>Pedido de chat completions.</summary>
    private sealed class ChatCompletionRequest
    {
        /// <summary>Modelo.</summary>
        public string Model { get; set; } = string.Empty;

        /// <summary>Temperatura.</summary>
        public double Temperature { get; set; }

        /// <summary>Teto de tokens.</summary>
        public int MaxTokens { get; set; }

        /// <summary>Formato JSON.</summary>
        public ResponseFormatPayload? ResponseFormat { get; set; }

        /// <summary>Mensagens.</summary>
        public IReadOnlyList<ChatMessage> Messages { get; set; } = [];
    }

    /// <summary>Mensagem do chat.</summary>
    /// <param name="Role">Papel.</param>
    /// <param name="Content">Conteúdo.</param>
    private sealed record ChatMessage(string Role, string Content);

    /// <summary>Formato de resposta.</summary>
    /// <param name="Type">Tipo, em geral json_object.</param>
    private sealed record ResponseFormatPayload(string Type);
}
