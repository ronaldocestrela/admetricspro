using FluentAssertions;
using SocialPublishing.Application.Planning.Copy;
using SocialPublishing.Domain.Connections;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Application;

/// <summary>
/// Testes do sanitizador de hashtags retornadas pela IA.
/// </summary>
public sealed class AiHashtagDraftSanitizerTests
{
    /// <summary>
    /// Duplicatas entre grupos são removidas preservando a ordem brand, niche, reach.
    /// </summary>
    [Fact]
    public void Sanitize_ComDuplicataEntreGrupos_RemoveDuplicataEMantemOrdem()
    {
        var draft = new GeneratedCopyDraft(
            "Legenda",
            ["marca"],
            ["MARCA", "nicho"],
            ["alcance"]);

        var result = AiHashtagDraftSanitizer.Sanitize(OrganicPlatform.Instagram, 30, draft);

        result.BrandHashtags.Should().ContainSingle().Which.Should().Be("marca");
        result.NicheHashtags.Should().ContainSingle().Which.Should().Be("nicho");
        result.ReachHashtags.Should().ContainSingle().Which.Should().Be("alcance");
    }

    /// <summary>
    /// Tags acima do teto efetivo da rede (TikTok 8) são truncadas.
    /// </summary>
    [Fact]
    public void Sanitize_TikTokAcimaDoTetoDaRede_TruncaEmOito()
    {
        var reach = Enumerable.Range(1, 10).Select(i => $"tag{i}").ToList();
        var draft = new GeneratedCopyDraft("Legenda", [], [], reach);

        var result = AiHashtagDraftSanitizer.Sanitize(OrganicPlatform.TikTok, 30, draft);

        var total = result.BrandHashtags.Count + result.NicheHashtags.Count + result.ReachHashtags.Count;
        total.Should().Be(8);
        result.ReachHashtags.Should().HaveCount(8);
    }

    /// <summary>
    /// Hashtags com espaço interno são descartadas.
    /// </summary>
    [Fact]
    public void Sanitize_ComEspacoInterno_DescartaTagInvalida()
    {
        var draft = new GeneratedCopyDraft("Legenda", ["tag valida"], [], []);

        var result = AiHashtagDraftSanitizer.Sanitize(OrganicPlatform.Instagram, 30, draft);

        result.BrandHashtags.Should().BeEmpty();
    }

    /// <summary>
    /// Normaliza prefixo # e espaços laterais.
    /// </summary>
    [Fact]
    public void Sanitize_ComHashEPadding_NormalizaToken()
    {
        var draft = new GeneratedCopyDraft("Legenda", ["  #Marca  "], [], []);

        var result = AiHashtagDraftSanitizer.Sanitize(OrganicPlatform.Instagram, 30, draft);

        result.BrandHashtags.Should().ContainSingle().Which.Should().Be("Marca");
    }
}