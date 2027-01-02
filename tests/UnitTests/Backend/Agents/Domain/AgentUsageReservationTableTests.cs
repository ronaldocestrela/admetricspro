using Agents.Domain.Runs;
using Agents.Domain.Usage;
using FluentAssertions;
using Xunit;

namespace UnitTests.Backend.Agents.Domain;

/// <summary>
/// Testes da tabela pessimista de reserva por <see cref="AgentKind"/> (Subfase 6.1).
/// </summary>
public sealed class AgentUsageReservationTableTests
{
    /// <summary>
    /// SEO e GEO reservam um crawl e 8000 tokens.
    /// </summary>
    [Theory]
    [InlineData(AgentKind.Seo)]
    [InlineData(AgentKind.Geo)]
    public void For_SeoOuGeo_DeveReservarCrawlETokens(AgentKind kind)
    {
        var lines = AgentUsageReservationTable.For(kind);

        lines.Should().BeEquivalentTo(
        [
            new AgentUsageReservationLine(AgentUsageClass.SiteCrawl, 1),
            new AgentUsageReservationLine(AgentUsageClass.LanguageTokens, 8_000),
        ]);
    }

    /// <summary>
    /// Estratégia, social e pago reservam só tokens.
    /// </summary>
    [Theory]
    [InlineData(AgentKind.Strategist)]
    [InlineData(AgentKind.SocialIdeation)]
    [InlineData(AgentKind.PaidMeta)]
    [InlineData(AgentKind.PaidGoogle)]
    [InlineData(AgentKind.PaidTikTok)]
    [InlineData(AgentKind.PaidBing)]
    public void For_KindsDeTexto_DeveReservarSomenteTokens(AgentKind kind)
    {
        AgentUsageReservationTable.For(kind).Should().Equal(
            new AgentUsageReservationLine(AgentUsageClass.LanguageTokens, 8_000));
    }

    /// <summary>
    /// Imagem reserva uma unidade Image.
    /// </summary>
    [Fact]
    public void For_ImageGeneration_DeveReservarUmaImagem()
    {
        AgentUsageReservationTable.For(AgentKind.ImageGeneration).Should().Equal(
            new AgentUsageReservationLine(AgentUsageClass.Image, 1));
    }

    /// <summary>
    /// Carrossel reserva uma imagem por slide.
    /// </summary>
    [Fact]
    public void For_ImageGenerationComCincoSlides_DeveReservarCincoImagens()
    {
        AgentUsageReservationTable.For(AgentKind.ImageGeneration, reservedImages: 5).Should().Equal(
            new AgentUsageReservationLine(AgentUsageClass.Image, 5));
    }

    /// <summary>
    /// Vídeo reserva 15 segundos.
    /// </summary>
    [Fact]
    public void For_VideoGeneration_DeveReservarQuinzeSegundos()
    {
        AgentUsageReservationTable.For(AgentKind.VideoGeneration).Should().Equal(
            new AgentUsageReservationLine(AgentUsageClass.VideoSeconds, 15));
    }
}
