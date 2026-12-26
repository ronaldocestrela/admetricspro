using FluentAssertions;
using SiteIntelligence.Application.Crawl;

namespace UnitTests.Backend.SiteIntelligence.Infrastructure;

/// <summary>
/// Testes do parser puro de sitemap.xml usado pelo coletor.
/// </summary>
public sealed class SitemapXmlParserTests
{
    /// <summary>
    /// Extrai loc do mesmo host e descarta URL de outro host.
    /// </summary>
    [Fact]
    public void ParseSameHost_QuandoHaOutroHost_DeveDescartarUrlEstrangeira()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
              <url><loc>https://cliente.example/oferta</loc></url>
              <url><loc>https://outro.example/externo</loc></url>
              <url><loc>https://cliente.example/sobre</loc></url>
            </urlset>
            """;

        var urls = SitemapXmlParser.ParseSameHost(xml, "cliente.example", 25);

        urls.Should().HaveCount(2);
        urls.Select(uri => uri.AbsolutePath).Should().Equal("/oferta", "/sobre");
    }

    /// <summary>
    /// O parser para no teto informado.
    /// </summary>
    [Fact]
    public void ParseSameHost_QuandoPassaDoTeto_DeveCortar()
    {
        var locs = string.Join(
            "",
            Enumerable.Range(1, 30).Select(i => $"<url><loc>https://cliente.example/p{i}</loc></url>"));
        var xml = $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
              {locs}
            </urlset>
            """;

        var urls = SitemapXmlParser.ParseSameHost(xml, "cliente.example", 25);

        urls.Should().HaveCount(25);
        urls[0].AbsolutePath.Should().Be("/p1");
        urls[^1].AbsolutePath.Should().Be("/p25");
    }

    /// <summary>
    /// XML inválido devolve lista vazia, sem lançar.
    /// </summary>
    [Fact]
    public void ParseSameHost_QuandoXmlInvalido_DeveDevolverVazio()
    {
        var urls = SitemapXmlParser.ParseSameHost("<not-xml", "cliente.example", 25);

        urls.Should().BeEmpty();
    }

    /// <summary>
    /// loc de outro host é listado sem entrar na amostra do mesmo host.
    /// </summary>
    [Fact]
    public void ParseOffHost_QuandoHaOutroHost_DeveDevolverUrlEstrangeira()
    {
        const string xml = """
            <urlset>
              <url><loc>https://cliente.example/oferta</loc></url>
              <url><loc>https://outro.example/externo</loc></url>
            </urlset>
            """;

        var urls = SitemapXmlParser.ParseOffHost(xml, "cliente.example");

        urls.Should().ContainSingle();
        urls[0].Host.Should().Be("outro.example");
    }

    /// <summary>
    /// Host comparado sem diferenciar maiúsculas.
    /// </summary>
    [Fact]
    public void ParseSameHost_QuandoHostDifereSoNaCaixa_DeveAceitar()
    {
        const string xml = """
            <urlset>
              <url><loc>https://Cliente.Example/Oferta</loc></url>
            </urlset>
            """;

        var urls = SitemapXmlParser.ParseSameHost(xml, "cliente.example", 25);

        urls.Should().ContainSingle();
    }
}
