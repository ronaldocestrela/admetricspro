using FluentAssertions;
using Master.Domain.Plans;

namespace UnitTests.Backend.Plans;

/// <summary>
/// Testes do teto mensal de uso dos agentes no plano (Subfase 6.1).
/// </summary>
public sealed class PlanAgentUsageLimitsTests
{
    /// <summary>
    /// Tetos não negativos, inclusive zero, são aceitos.
    /// </summary>
    [Fact]
    public void Create_WithNonNegativeCeilings_ShouldSucceed()
    {
        var result = PlanAgentUsageLimits.Create(0, 10, 60, 5);

        result.IsSuccess.Should().BeTrue();
        result.Value.MonthlyLanguageTokens.Should().Be(0);
        result.Value.MonthlyImages.Should().Be(10);
        result.Value.MonthlyVideoSeconds.Should().Be(60);
        result.Value.MonthlySiteCrawls.Should().Be(5);
    }

    /// <summary>
    /// Token negativo falha com Plan.InvalidLanguageTokens.
    /// </summary>
    [Fact]
    public void Create_WithNegativeLanguageTokens_ShouldFail()
    {
        var result = PlanAgentUsageLimits.Create(-1, 0, 0, 0);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Plan.InvalidLanguageTokens");
    }

    /// <summary>
    /// Imagem negativa falha com Plan.InvalidImages.
    /// </summary>
    [Fact]
    public void Create_WithNegativeImages_ShouldFail()
    {
        var result = PlanAgentUsageLimits.Create(0, -1, 0, 0);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Plan.InvalidImages");
    }

    /// <summary>
    /// Segundo de vídeo negativo falha com Plan.InvalidVideoSeconds.
    /// </summary>
    [Fact]
    public void Create_WithNegativeVideoSeconds_ShouldFail()
    {
        var result = PlanAgentUsageLimits.Create(0, 0, -1, 0);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Plan.InvalidVideoSeconds");
    }

    /// <summary>
    /// Crawl negativo falha com Plan.InvalidSiteCrawls.
    /// </summary>
    [Fact]
    public void Create_WithNegativeSiteCrawls_ShouldFail()
    {
        var result = PlanAgentUsageLimits.Create(0, 0, 0, -1);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Plan.InvalidSiteCrawls");
    }

    /// <summary>
    /// Fallback por tier cobre Trial, Starter, Pro e Enterprise.
    /// </summary>
    [Theory]
    [InlineData("Trial", 50_000, 10, 60, 5)]
    [InlineData("Starter", 200_000, 50, 300, 20)]
    [InlineData("Pro", 1_000_000, 200, 1_800, 100)]
    public void DefaultForTier_ShouldMatchCatalog(string tier, int tokens, int images, int video, int crawls)
    {
        var limits = PlanAgentUsageLimits.DefaultForTierName(tier);

        limits.MonthlyLanguageTokens.Should().Be(tokens);
        limits.MonthlyImages.Should().Be(images);
        limits.MonthlyVideoSeconds.Should().Be(video);
        limits.MonthlySiteCrawls.Should().Be(crawls);
    }

    /// <summary>
    /// Enterprise não impõe teto prático nas quatro classes.
    /// </summary>
    [Fact]
    public void DefaultForTier_Enterprise_ShouldBeUnbounded()
    {
        var limits = PlanAgentUsageLimits.DefaultForTierName("Enterprise");

        limits.MonthlyLanguageTokens.Should().Be(int.MaxValue);
        limits.MonthlyImages.Should().Be(int.MaxValue);
        limits.MonthlyVideoSeconds.Should().Be(int.MaxValue);
        limits.MonthlySiteCrawls.Should().Be(int.MaxValue);
    }
}
