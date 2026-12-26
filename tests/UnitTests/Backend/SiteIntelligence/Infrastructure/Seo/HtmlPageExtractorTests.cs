using FluentAssertions;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Infrastructure.Seo;

namespace UnitTests.Backend.SiteIntelligence.Infrastructure.Seo;

/// <summary>
/// Testes do extrator HTML usado pelas regras SEO. Sem rede.
/// </summary>
public sealed class HtmlPageExtractorTests
{
    private readonly AngleSharpHtmlPageExtractor _extractor = new();

    /// <summary>
    /// Extrai title, description, canonical, h1, imagem, JSON-LD e texto visível.
    /// </summary>
    [Fact]
    public void Extract_QuandoHtmlCompleto_DeveMapearCampos()
    {
        var page = Page(
            "https://cliente.example/",
            """
            <html>
              <head>
                <title>Oferta principal</title>
                <meta name="description" content="Texto da oferta." />
                <link rel="canonical" href="https://cliente.example/" />
                <script type="application/ld+json">{"@type":"Organization","name":"Acme"}</script>
              </head>
              <body>
                <h1>Oferta principal</h1>
                <img src="/logo.png" alt="Logo" />
                <a href="/sobre">Sobre</a>
                <p>Conteúdo visível da página de oferta com texto suficiente.</p>
              </body>
            </html>
            """);

        var extracted = _extractor.Extract(page);

        extracted.Url.Should().Be("https://cliente.example/");
        extracted.Title.Should().Be("Oferta principal");
        extracted.MetaDescription.Should().Be("Texto da oferta.");
        extracted.CanonicalHref.Should().Be("https://cliente.example/");
        extracted.H1Texts.Should().Equal("Oferta principal");
        extracted.Images.Should().ContainSingle(image => image.HasAlt && image.Alt == "Logo");
        extracted.JsonLdDocuments.Should().ContainSingle(json => json.Contains("Organization", StringComparison.Ordinal));
        extracted.InternalHrefs.Should().Contain("https://cliente.example/sobre");
        extracted.VisibleText.Should().Contain("Conteúdo visível");
        extracted.VisibleText.Should().NotContain("<p>");
    }

    /// <summary>
    /// Title, description e canonical ausentes ficam nulos; h1 vazio.
    /// </summary>
    [Fact]
    public void Extract_QuandoMetadadosAusentes_DeveDevolverNulos()
    {
        var extracted = _extractor.Extract(Page("https://cliente.example/", "<html><body><p>oi</p></body></html>"));

        extracted.Title.Should().BeNull();
        extracted.MetaDescription.Should().BeNull();
        extracted.CanonicalHref.Should().BeNull();
        extracted.H1Texts.Should().BeEmpty();
        extracted.JsonLdDocuments.Should().BeEmpty();
    }

    /// <summary>
    /// Canonical relativo é resolvido contra a URL da página.
    /// </summary>
    [Fact]
    public void Extract_QuandoCanonicalRelativo_DeveResolverAbsoluto()
    {
        var extracted = _extractor.Extract(Page(
            "https://cliente.example/oferta",
            """<html><head><link rel="canonical" href="/oferta" /></head><body></body></html>"""));

        extracted.CanonicalHref.Should().Be("https://cliente.example/oferta");
    }

    /// <summary>
    /// Diretivas noindex vêm de meta robots, googlebot e do header X-Robots-Tag.
    /// </summary>
    [Fact]
    public void Extract_QuandoNoIndexEmMetaEHeader_DeveColetarDiretivas()
    {
        var page = Page(
            "https://cliente.example/",
            """
            <html>
              <head>
                <meta name="robots" content="noindex, nofollow" />
                <meta name="googlebot" content="noindex" />
              </head>
              <body></body>
            </html>
            """,
            xRobotsTag: "noindex");

        var extracted = _extractor.Extract(page);

        extracted.RobotsDirectives.Should().Contain("noindex");
        extracted.HasNoIndex.Should().BeTrue();
    }

    /// <summary>
    /// Imagem sem atributo alt é marcada; alt vazio conta como presente.
    /// </summary>
    [Fact]
    public void Extract_QuandoImagemSemAlt_DeveMarcarAusencia()
    {
        var extracted = _extractor.Extract(Page(
            "https://cliente.example/",
            """
            <html><body>
              <img src="/a.png" />
              <img src="/b.png" alt="" />
            </body></html>
            """));

        extracted.Images.Should().HaveCount(2);
        extracted.Images[0].HasAlt.Should().BeFalse();
        extracted.Images[1].HasAlt.Should().BeTrue();
        extracted.Images[1].Alt.Should().BeEmpty();
    }

    /// <summary>
    /// Href de outro host não entra na lista interna; mailto e âncora são ignorados.
    /// </summary>
    [Fact]
    public void Extract_QuandoHrefExternoOuNaoHttp_DeveIgnorar()
    {
        var extracted = _extractor.Extract(Page(
            "https://cliente.example/",
            """
            <html><body>
              <a href="https://outro.example/x">fora</a>
              <a href="mailto:a@b.c">mail</a>
              <a href="#topo">topo</a>
              <a href="/local">local</a>
            </body></html>
            """));

        extracted.InternalHrefs.Should().Equal("https://cliente.example/local");
    }

    /// <summary>
    /// Script e style não entram no texto visível.
    /// </summary>
    [Fact]
    public void Extract_QuandoHaScriptEStyle_DeveOmitirDoTextoVisivel()
    {
        var extracted = _extractor.Extract(Page(
            "https://cliente.example/",
            """
            <html>
              <head><style>.x{color:red}</style><script>var hidden = "segredo";</script></head>
              <body><p>Texto público</p></body>
            </html>
            """));

        extracted.VisibleText.Should().Contain("Texto público");
        extracted.VisibleText.Should().NotContain("segredo");
        extracted.VisibleText.Should().NotContain("color:red");
    }

    /// <summary>
    /// FAQ visível é detectado por texto ou por bloco com identificador faq.
    /// </summary>
    [Fact]
    public void Extract_QuandoFaqVisivel_DeveMarcarHasVisibleFaq()
    {
        var byText = _extractor.Extract(Page(
            "https://cliente.example/",
            "<html><body><h2>Perguntas frequentes</h2><p>Como contrato?</p></body></html>"));
        var byId = _extractor.Extract(Page(
            "https://cliente.example/",
            """<html><body><section id="faq"><p>Dúvida</p></section></body></html>"""));
        var none = _extractor.Extract(Page(
            "https://cliente.example/",
            "<html><body><p>Sem bloco de dúvidas.</p></body></html>"));

        byText.HasVisibleFaq.Should().BeTrue();
        byId.HasVisibleFaq.Should().BeTrue();
        none.HasVisibleFaq.Should().BeFalse();
    }

    /// <summary>
    /// Página sem corpo HTML devolve extração vazia, sem lançar.
    /// </summary>
    [Fact]
    public void Extract_QuandoCorpoNulo_DeveDevolverVazio()
    {
        var extracted = _extractor.Extract(new SiteCrawledPage(
            "https://cliente.example/",
            200,
            "text/html",
            null,
            true));

        extracted.Title.Should().BeNull();
        extracted.VisibleText.Should().BeEmpty();
        extracted.H1Texts.Should().BeEmpty();
    }

    private static SiteCrawledPage Page(string url, string body, string? xRobotsTag = null) =>
        new(url, 200, "text/html", body, true, xRobotsTag);
}
