using System.Text.Json;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Application.Ideation;

/// <summary>
/// Converte o JSON do modelo em <see cref="ContentIdeaPackProposal"/>.
/// </summary>
public static class SocialIdeationProposalParser
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>
    /// Interpreta o JSON candidato.
    /// </summary>
    /// <param name="payloadJson">JSON do modelo, com ou sem cerca markdown.</param>
    /// <returns>Proposta ou <see cref="SocialErrors.IdeaPackInvalid"/>.</returns>
    public static Result<ContentIdeaPackProposal> Parse(string payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return Result<ContentIdeaPackProposal>.Failure(SocialErrors.IdeaPackInvalid);
        }

        try
        {
            var json = StripMarkdownFence(payloadJson);
            var payload = JsonSerializer.Deserialize<ModelPackPayload>(json, JsonOptions);
            if (payload?.Ideas is null || payload.Ideas.Count == 0)
            {
                return Result<ContentIdeaPackProposal>.Failure(SocialErrors.IdeaPackInvalid);
            }

            var ideas = new List<ContentIdeaProposal>(payload.Ideas.Count);
            foreach (var item in payload.Ideas)
            {
                if (!DateOnly.TryParse(item.LocalDate, out var localDate)
                    || !TryParseEnum<OrganicPlatform>(item.Platform, out var platform)
                    || !TryParseEnum<OrganicPostFormat>(item.Format, out var format)
                    || !TryParseEnum<ContentPillar>(item.Pillar, out var pillar)
                    || !Guid.TryParse(item.StrategyProposalId, out var strategyId))
                {
                    return Result<ContentIdeaPackProposal>.Failure(SocialErrors.IdeaPackInvalid);
                }

                ideas.Add(new ContentIdeaProposal(
                    localDate,
                    platform,
                    format,
                    pillar,
                    item.Hook ?? string.Empty,
                    item.Angle ?? string.Empty,
                    item.Cta ?? string.Empty,
                    strategyId,
                    item.StrategyCitation ?? string.Empty,
                    item.VisualDirection,
                    item.Scenes?.Select(scene => new ContentIdeaScene(scene.Text ?? string.Empty)).ToList(),
                    item.Slides?.Select(slide => new ContentIdeaSlide(slide.Title ?? string.Empty, slide.VisualDirection ?? string.Empty)).ToList()));
            }

            return Result<ContentIdeaPackProposal>.Success(new ContentIdeaPackProposal(ideas));
        }
        catch (JsonException)
        {
            return Result<ContentIdeaPackProposal>.Failure(SocialErrors.IdeaPackInvalid);
        }
    }

    private static bool TryParseEnum<T>(string? value, out T result)
        where T : struct, Enum
    {
        result = default;
        return !string.IsNullOrWhiteSpace(value) && Enum.TryParse(value.Trim(), ignoreCase: true, out result);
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

    private sealed class ModelPackPayload
    {
        public List<ModelIdeaPayload>? Ideas { get; set; }
    }

    private sealed class ModelIdeaPayload
    {
        public string? LocalDate { get; set; }

        public string? Platform { get; set; }

        public string? Format { get; set; }

        public string? Pillar { get; set; }

        public string? Hook { get; set; }

        public string? Angle { get; set; }

        public string? Cta { get; set; }

        public string? StrategyProposalId { get; set; }

        public string? StrategyCitation { get; set; }

        public string? VisualDirection { get; set; }

        public List<ModelScenePayload>? Scenes { get; set; }

        public List<ModelSlidePayload>? Slides { get; set; }
    }

    private sealed class ModelScenePayload
    {
        public string? Text { get; set; }
    }

    private sealed class ModelSlidePayload
    {
        public string? Title { get; set; }

        public string? VisualDirection { get; set; }
    }
}
