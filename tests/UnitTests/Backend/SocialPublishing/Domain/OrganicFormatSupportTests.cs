using FluentAssertions;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Domain;

/// <summary>
/// Testes da matriz rede × formato de publicação orgânica.
/// </summary>
public sealed class OrganicFormatSupportTests
{
    /// <summary>
    /// Combinações ilegais devolvem <see cref="SocialErrors.FormatNotAllowedOnPlatform"/>.
    /// </summary>
    [Theory]
    [InlineData(OrganicPlatform.TikTok, OrganicPostFormat.StoryImage)]
    [InlineData(OrganicPlatform.TikTok, OrganicPostFormat.StoryVideo)]
    [InlineData(OrganicPlatform.FacebookPage, OrganicPostFormat.Reel)]
    [InlineData(OrganicPlatform.Instagram, OrganicPostFormat.TikTokVideo)]
    [InlineData(OrganicPlatform.TikTok, OrganicPostFormat.FeedCarousel)]
    public void Validate_CombinacaoIlegal_DeveRetornarFormatNotAllowedOnPlatform(
        OrganicPlatform platform,
        OrganicPostFormat format)
    {
        var result = OrganicFormatSupport.Validate(platform, format);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.FormatNotAllowedOnPlatform.Code);
    }

    /// <summary>
    /// Combinações legais da matriz passam.
    /// </summary>
    [Theory]
    [InlineData(OrganicPlatform.Instagram, OrganicPostFormat.StoryImage)]
    [InlineData(OrganicPlatform.FacebookPage, OrganicPostFormat.StoryVideo)]
    [InlineData(OrganicPlatform.Instagram, OrganicPostFormat.Reel)]
    [InlineData(OrganicPlatform.TikTok, OrganicPostFormat.TikTokVideo)]
    [InlineData(OrganicPlatform.FacebookPage, OrganicPostFormat.FeedCarousel)]
    [InlineData(OrganicPlatform.TikTok, OrganicPostFormat.FeedImage)]
    public void Validate_CombinacaoLegal_DeveTerSucesso(OrganicPlatform platform, OrganicPostFormat format)
    {
        OrganicFormatSupport.Validate(platform, format).IsSuccess.Should().BeTrue();
    }
}
