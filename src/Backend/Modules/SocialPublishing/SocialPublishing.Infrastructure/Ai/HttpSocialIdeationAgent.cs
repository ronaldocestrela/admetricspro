using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BuildingBlocks.Domain.Primitives;
using Microsoft.Extensions.Options;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation;
using SocialPublishing.Application.Options;
using SocialPublishing.Domain;

namespace SocialPublishing.Infrastructure.Ai;

/// <summary>
/// Adaptador HTTP que propõe pacotes de ideias via chat completions compatível com OpenAI.
/// </summary>
public sealed class HttpSocialIdeationAgent : ISocialIdeationAgent
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _httpClient;
    private readonly SocialAiOptions _options;

    /// <summary>
    /// Inicializa o adaptador.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP nomeado.</param>
    /// <param name="options">Opções SocialAi.</param>
    public HttpSocialIdeationAgent(HttpClient httpClient, IOptions<SocialAiOptions> options)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
    }

    /// <inheritdoc />
    public async Task<Result<SocialIdeationAgentResult>> ProposeAsync(
        SocialIdeationDossier dossier,
        string? correctionHint,
        CancellationToken cancellationToken = default)
    {
        var model = string.IsNullOrWhiteSpace(_options.IdeationModel) ? _options.Model : _options.IdeationModel;
        if (string.IsNullOrWhiteSpace(_options.BaseUrl) ||
            string.IsNullOrWhiteSpace(model) ||
            string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            return Result<SocialIdeationAgentResult>.Failure(SocialErrors.AiConfigurationMissing);
        }

        var maxTokens = _options.IdeationMaxTokens > 0 ? _options.IdeationMaxTokens : _options.MaxTokens;
        var systemPrompt =
            "Você é um social media. Responda APENAS com JSON válido no formato " +
            "{\"ideas\":[{\"localDate\":\"yyyy-MM-dd\",\"platform\":\"Instagram|FacebookPage|TikTok\",\"format\":\"FeedImage|FeedCarousel|Reel|TikTokVideo|StoryImage|StoryVideo\",\"pillar\":\"Authority|Sale|Connection|SocialProof\",\"hook\":\"...\",\"angle\":\"...\",\"cta\":\"...\",\"strategyProposalId\":\"guid\",\"strategyCitation\":\"plan.d30.0|message.attract\",\"visualDirection\":\"...\",\"scenes\":[{\"text\":\"...\"}],\"slides\":[{\"title\":\"...\",\"visualDirection\":\"...\"}]}]}. " +
            "Não inclua markdown, token, HTML nem texto fora do JSON.";

        var user = new StringBuilder();
        user.AppendLine(SocialIdeationDossierPrompt.ToPromptText(dossier));
        if (!string.IsNullOrWhiteSpace(correctionHint))
        {
            user.AppendLine("Corrija o pacote anterior. Erro do gate:");
            user.AppendLine(correctionHint.Trim());
        }

        var payload = new ChatCompletionRequest
        {
            Model = model,
            Temperature = _options.Temperature,
            MaxTokens = maxTokens,
            Messages =
            [
                new ChatMessage("system", systemPrompt),
                new ChatMessage("user", user.ToString()),
            ],
        };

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
                return Result<SocialIdeationAgentResult>.Failure(SocialErrors.IdeaPackInvalid);
            }

            var envelope = await response.Content.ReadFromJsonAsync<ChatCompletionResponse>(JsonOptions, cancellationToken);
            var content = envelope?.Choices?.FirstOrDefault()?.Message?.Content;
            if (string.IsNullOrWhiteSpace(content))
            {
                return Result<SocialIdeationAgentResult>.Failure(SocialErrors.IdeaPackInvalid);
            }

            var tokens = envelope?.Usage?.TotalTokens ?? Math.Max(1, content.Length / 4);
            return Result<SocialIdeationAgentResult>.Success(new SocialIdeationAgentResult(content.Trim(), tokens));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result<SocialIdeationAgentResult>.Failure(SocialErrors.IdeaPackInvalid);
        }
        catch (HttpRequestException)
        {
            return Result<SocialIdeationAgentResult>.Failure(SocialErrors.IdeaPackInvalid);
        }
        catch (JsonException)
        {
            return Result<SocialIdeationAgentResult>.Failure(SocialErrors.IdeaPackInvalid);
        }
    }

    private sealed class ChatCompletionRequest
    {
        public string Model { get; set; } = string.Empty;

        public double Temperature { get; set; }

        public int MaxTokens { get; set; }

        public IReadOnlyList<ChatMessage> Messages { get; set; } = [];
    }

    private sealed record ChatMessage(string Role, string Content);

    private sealed class ChatCompletionResponse
    {
        public IReadOnlyList<ChatChoice>? Choices { get; set; }

        public ChatUsage? Usage { get; set; }
    }

    private sealed class ChatChoice
    {
        public ChatChoiceMessage? Message { get; set; }
    }

    private sealed class ChatChoiceMessage
    {
        public string? Content { get; set; }
    }

    private sealed class ChatUsage
    {
        public int TotalTokens { get; set; }
    }
}
