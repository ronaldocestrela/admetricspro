using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BuildingBlocks.Domain.Primitives;
using Microsoft.Extensions.Options;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Options;
using SocialPublishing.Application.Planning.Agent;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Planning;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Infrastructure.Ai;

/// <summary>
/// Adaptador HTTP que propõe cronogramas editoriais via chat completions compatível com OpenAI.
/// </summary>
public sealed class HttpEditorialPlanningAgent : IEditorialPlanningAgent
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _httpClient;
    private readonly SocialAiOptions _options;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="HttpEditorialPlanningAgent"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP nomeado.</param>
    /// <param name="options">Opções SocialAi.</param>
    public HttpEditorialPlanningAgent(HttpClient httpClient, IOptions<SocialAiOptions> options)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
    }

    /// <inheritdoc />
    public async Task<Result<EditorialPlanningAgentResult>> ProposeAsync(
        EditorialPlanningDossier dossier,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.BaseUrl) ||
            string.IsNullOrWhiteSpace(_options.Model) ||
            string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            return Result<EditorialPlanningAgentResult>.Failure(SocialErrors.AiConfigurationMissing);
        }

        var systemPrompt =
            "Você é um estrategista de conteúdo orgânico. Responda APENAS com JSON válido no formato: " +
            "{\"rationale\":\"...\",\"slots\":[{\"local_date\":\"yyyy-MM-dd\",\"pillar\":\"Authority|Sale|Connection|SocialProof\",\"platform\":\"Instagram|FacebookPage|TikTok\",\"format\":\"FeedImage|FeedCarousel|Reel|TikTokVideo\"}]}. " +
            "Não inclua markdown nem texto fora do JSON.";

        var payload = new ChatCompletionRequest
        {
            Model = _options.Model,
            Temperature = _options.Temperature,
            MaxTokens = _options.MaxTokens,
            Messages =
            [
                new ChatMessage("system", systemPrompt),
                new ChatMessage("user", EditorialPlanningDossierPrompt.ToPromptText(dossier)),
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
                return Result<EditorialPlanningAgentResult>.Failure(SocialErrors.PlanAgentFailed);
            }

            var envelope = await response.Content.ReadFromJsonAsync<ChatCompletionResponse>(JsonOptions, cancellationToken);
            var content = envelope?.Choices?.FirstOrDefault()?.Message?.Content;
            if (string.IsNullOrWhiteSpace(content))
            {
                return Result<EditorialPlanningAgentResult>.Failure(SocialErrors.PlanAgentFailed);
            }

            var json = StripMarkdownFence(content);
            var parsed = JsonSerializer.Deserialize<ModelPlanningPayload>(json, JsonOptions);
            if (parsed is null || string.IsNullOrWhiteSpace(parsed.Rationale) || parsed.Slots is null || parsed.Slots.Count == 0)
            {
                return Result<EditorialPlanningAgentResult>.Failure(SocialErrors.PlanAgentFailed);
            }

            var slots = new List<EditorialPlanProposalSlot>();
            foreach (var item in parsed.Slots)
            {
                if (!DateOnly.TryParse(item.LocalDate, out var localDate))
                {
                    return Result<EditorialPlanningAgentResult>.Failure(SocialErrors.PlanAgentFailed);
                }

                if (!TryParseEnum<ContentPillar>(item.Pillar, out var pillar) ||
                    !TryParseEnum<OrganicPlatform>(item.Platform, out var platform) ||
                    !TryParseEnum<OrganicPostFormat>(item.Format, out var format))
                {
                    return Result<EditorialPlanningAgentResult>.Failure(SocialErrors.PlanAgentFailed);
                }

                slots.Add(new EditorialPlanProposalSlot(localDate, pillar, platform, format));
            }

            var proposal = new EditorialPlanProposal(slots);
            return Result<EditorialPlanningAgentResult>.Success(
                new EditorialPlanningAgentResult(proposal, parsed.Rationale.Trim()));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result<EditorialPlanningAgentResult>.Failure(SocialErrors.PlanAgentFailed);
        }
        catch (HttpRequestException)
        {
            return Result<EditorialPlanningAgentResult>.Failure(SocialErrors.PlanAgentFailed);
        }
        catch (JsonException)
        {
            return Result<EditorialPlanningAgentResult>.Failure(SocialErrors.PlanAgentFailed);
        }
    }

    private static bool TryParseEnum<T>(string? value, out T result)
        where T : struct, Enum
    {
        result = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return Enum.TryParse(value.Trim(), ignoreCase: true, out result);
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
    }

    private sealed class ChatChoice
    {
        public ChatChoiceMessage? Message { get; set; }
    }

    private sealed class ChatChoiceMessage
    {
        public string? Content { get; set; }
    }

    private sealed class ModelPlanningPayload
    {
        public string? Rationale { get; set; }

        public IReadOnlyList<ModelPlanningSlot>? Slots { get; set; }
    }

    private sealed class ModelPlanningSlot
    {
        public string? LocalDate { get; set; }

        public string? Pillar { get; set; }

        public string? Platform { get; set; }

        public string? Format { get; set; }
    }
}