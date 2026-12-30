using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BuildingBlocks.Domain.Primitives;
using Microsoft.Extensions.Options;
using SiteIntelligence.Application.Geo;
using SiteIntelligence.Application.Options;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Domain;

namespace SiteIntelligence.Infrastructure.Geo;

/// <summary>
/// Adaptador HTTP da síntese GEO via chat completions compatível com OpenAI.
/// </summary>
public sealed class HttpGeoReportSummarizer : IGeoReportSummarizer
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
    private readonly SiteAiOptions _options;

    /// <summary>
    /// Inicializa o adaptador com o cliente HTTP e as opções SiteAi.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP tipado.</param>
    /// <param name="options">URL, modelo e chave. A chave não entra em log.</param>
    public HttpGeoReportSummarizer(HttpClient httpClient, IOptions<SiteAiOptions> options)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value ?? new SiteAiOptions();
    }

    /// <inheritdoc />
    public async Task<Result<SeoReportSynthesisDraft>> SummarizeAsync(
        GeoReportSummaryRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(_options.BaseUrl)
            || string.IsNullOrWhiteSpace(_options.Model)
            || string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            return Result<SeoReportSynthesisDraft>.Failure(SiteIntelligenceErrors.SummaryUnavailable);
        }

        var payload = new ChatCompletionRequest
        {
            Model = _options.Model,
            Temperature = _options.Temperature,
            MaxTokens = _options.MaxTokens,
            ResponseFormat = new ResponseFormatPayload("json_object"),
            Messages =
            [
                new ChatMessage(
                    "system",
                    "Você redige o sumário e o plano de ação de um relatório GEO de citabilidade em respostas de IA. " +
                    "Responda APENAS com JSON válido no formato: " +
                    "{\"summary\":\"...\",\"actions\":[{\"findingCode\":\"...\",\"effort\":\"Low|Medium|High\",\"impact\":\"Low|Medium|High\"}]}. " +
                    "Não invente código de achado. Não inclua markdown nem texto fora do JSON. " +
                    "O relatório diz o que fazer e não edita o site."),
                new ChatMessage("user", BuildUserPrompt(request)),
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
            if (!response.IsSuccessStatusCode)
            {
                return Result<SeoReportSynthesisDraft>.Failure(SiteIntelligenceErrors.SummaryUnavailable);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (!TryReadContent(document.RootElement, out var content, out var tokens))
            {
                return Result<SeoReportSynthesisDraft>.Failure(SiteIntelligenceErrors.SummaryUnavailable);
            }

            var json = ExtractJsonObject(content);
            var parsed = JsonSerializer.Deserialize<ModelSynthesisPayload>(json, JsonOptions);
            if (parsed is null)
            {
                return Result<SeoReportSynthesisDraft>.Failure(SiteIntelligenceErrors.SummaryUnavailable);
            }

            var actions = (parsed.Actions ?? [])
                .Select(action => new SeoReportActionDraft(action.FindingCode, action.Effort, action.Impact))
                .ToList();

            return Result<SeoReportSynthesisDraft>.Success(new SeoReportSynthesisDraft(
                parsed.Summary,
                actions,
                tokens));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result<SeoReportSynthesisDraft>.Failure(SiteIntelligenceErrors.SummaryUnavailable);
        }
        catch (HttpRequestException)
        {
            return Result<SeoReportSynthesisDraft>.Failure(SiteIntelligenceErrors.SummaryUnavailable);
        }
        catch (JsonException)
        {
            return Result<SeoReportSynthesisDraft>.Failure(SiteIntelligenceErrors.SummaryUnavailable);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result<SeoReportSynthesisDraft>.Failure(SiteIntelligenceErrors.SummaryUnavailable);
        }
    }

    private static string BuildUserPrompt(GeoReportSummaryRequest request)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Redija o sumário e as ações somente com os achados abaixo.");
        builder.Append("Oferta: ").AppendLine(request.Offer ?? string.Empty);
        builder.Append("País: ").AppendLine(request.MarketCountry ?? string.Empty);
        builder.Append("Cidade: ").AppendLine(request.MarketCity ?? string.Empty);
        builder.AppendLine("Achados:");
        foreach (var finding in request.Findings)
        {
            builder.Append("- código=").Append(finding.Code)
                .Append("; severidade=").Append(finding.Severity)
                .Append("; url=").Append(finding.Url ?? string.Empty)
                .Append("; evidência=").Append(finding.Evidence)
                .Append("; recomendação=").Append(finding.Recommendation)
                .AppendLine();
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
                stripped = stripped[(firstBreak + 1)..];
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

    /// <summary>
    /// Pedido de chat completions.
    /// </summary>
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

    /// <summary>
    /// Mensagem do chat.
    /// </summary>
    /// <param name="Role">Papel.</param>
    /// <param name="Content">Conteúdo.</param>
    private sealed record ChatMessage(string Role, string Content);

    /// <summary>
    /// Formato de resposta.
    /// </summary>
    /// <param name="Type">Tipo, em geral json_object.</param>
    private sealed record ResponseFormatPayload(string Type);

    /// <summary>
    /// JSON interno devolvido pelo modelo.
    /// </summary>
    private sealed class ModelSynthesisPayload
    {
        /// <summary>Sumário.</summary>
        public string? Summary { get; set; }

        /// <summary>Ações.</summary>
        public List<ModelActionPayload>? Actions { get; set; }
    }

    /// <summary>
    /// Ação no JSON do modelo.
    /// </summary>
    private sealed class ModelActionPayload
    {
        /// <summary>Código do achado.</summary>
        public string? FindingCode { get; set; }

        /// <summary>Esforço.</summary>
        public string? Effort { get; set; }

        /// <summary>Impacto.</summary>
        public string? Impact { get; set; }
    }
}
