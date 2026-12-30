using FluentAssertions;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Domain;

/// <summary>
/// Testes do agregado <see cref="ContentIdeaPack"/>.
/// </summary>
public sealed class ContentIdeaPackTests
{
    /// <summary>
    /// Pacote proposto nasce em Proposed com ideias não dropadas.
    /// </summary>
    [Fact]
    public void CreateProposed_ComIdeias_DeveNascerProposed()
    {
        var idea = ContentIdea.Create(
            new DateOnly(2026, 11, 3),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Gancho",
            "Ângulo",
            "CTA",
            Guid.NewGuid(),
            "plan.d30.0",
            "Direção",
            scenes: null,
            slides: null,
            forbiddenTerms: []).Value;

        var result = ContentIdeaPack.CreateProposed(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            idea.StrategyProposalId,
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            "America/Sao_Paulo",
            postsPerWeek: 5,
            [idea]);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(ContentIdeaPackStatus.Proposed);
        result.Value.Ideas.Should().ContainSingle();
        result.Value.Ideas[0].Dropped.Should().BeFalse();
    }

    /// <summary>
    /// Pacote sem ideia deve ser recusado.
    /// </summary>
    [Fact]
    public void CreateProposed_SemIdeias_DeveRetornarIdeaPackInvalid()
    {
        var result = ContentIdeaPack.CreateProposed(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            "America/Sao_Paulo",
            5,
            []);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
    }
}
