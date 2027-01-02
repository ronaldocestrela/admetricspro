using FluentAssertions;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Domain;

/// <summary>
/// Testes da fábrica de <see cref="ContentIdea"/>.
/// </summary>
public sealed class ContentIdeaTests
{
    private static readonly Guid StrategyId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
    private static readonly DateOnly LocalDate = new(2026, 11, 3);

    /// <summary>
    /// Ideia de feed com campos obrigatórios deve nascer válida e não dropada.
    /// </summary>
    [Fact]
    public void Create_FeedImageCompleta_DeveTerSucesso()
    {
        var result = ContentIdea.Create(
            LocalDate,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Gancho",
            "Ângulo",
            "Saiba mais",
            StrategyId,
            "plan.d30.0",
            visualDirection: "Produto em fundo claro",
            scenes: null,
            slides: null,
            forbiddenTerms: []);

        result.IsSuccess.Should().BeTrue();
        result.Value.Dropped.Should().BeFalse();
        result.Value.Hook.Should().Be("Gancho");
        result.Value.StrategyProposalId.Should().Be(StrategyId);
        result.Value.StrategyCitation.Should().Be("plan.d30.0");
    }

    /// <summary>
    /// Campo obrigatório vazio deve recusar a ideia.
    /// </summary>
    [Theory]
    [InlineData("", "Ângulo", "CTA", "plan.d30.0")]
    [InlineData("Gancho", "", "CTA", "plan.d30.0")]
    [InlineData("Gancho", "Ângulo", "", "plan.d30.0")]
    [InlineData("Gancho", "Ângulo", "CTA", "")]
    public void Create_CampoObrigatorioVazio_DeveRetornarIdeaPackInvalid(
        string hook,
        string angle,
        string cta,
        string citation)
    {
        var result = ContentIdea.Create(
            LocalDate,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            hook,
            angle,
            cta,
            StrategyId,
            citation,
            visualDirection: "Direção",
            scenes: null,
            slides: null,
            forbiddenTerms: []);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
    }

    /// <summary>
    /// Estratégia vazia deve recusar a ideia.
    /// </summary>
    [Fact]
    public void Create_SemStrategyProposalId_DeveRetornarIdeaPackInvalid()
    {
        var result = ContentIdea.Create(
            LocalDate,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Gancho",
            "Ângulo",
            "CTA",
            Guid.Empty,
            "plan.d30.0",
            visualDirection: "Direção",
            scenes: null,
            slides: null,
            forbiddenTerms: []);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
    }

    /// <summary>
    /// Formatos de vídeo exigem roteiro com ao menos uma cena.
    /// </summary>
    [Theory]
    [InlineData(OrganicPlatform.Instagram, OrganicPostFormat.Reel)]
    [InlineData(OrganicPlatform.TikTok, OrganicPostFormat.TikTokVideo)]
    [InlineData(OrganicPlatform.Instagram, OrganicPostFormat.StoryVideo)]
    public void Create_VideoSemCenas_DeveRetornarIdeaPackInvalid(
        OrganicPlatform platform,
        OrganicPostFormat format)
    {
        var result = ContentIdea.Create(
            LocalDate,
            platform,
            format,
            ContentPillar.Connection,
            "Gancho",
            "Ângulo",
            "CTA",
            StrategyId,
            "message.attract",
            visualDirection: null,
            scenes: [],
            slides: null,
            forbiddenTerms: []);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
    }

    /// <summary>
    /// Roteiro acima do teto de cenas deve ser recusado.
    /// </summary>
    [Fact]
    public void Create_VideoComCenasAcimaDoTeto_DeveRetornarIdeaPackInvalid()
    {
        var scenes = Enumerable.Range(0, ContentIdeaLimits.MaxScenes + 1)
            .Select(i => new ContentIdeaScene($"Cena {i}"))
            .ToList();

        var result = ContentIdea.Create(
            LocalDate,
            OrganicPlatform.Instagram,
            OrganicPostFormat.Reel,
            ContentPillar.Connection,
            "Gancho",
            "Ângulo",
            "CTA",
            StrategyId,
            "message.attract",
            visualDirection: null,
            scenes,
            slides: null,
            forbiddenTerms: []);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
    }

    /// <summary>
    /// Carrossel exige de 2 a 10 slides com título e direção visual.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(11)]
    public void Create_CarrosselComContagemInvalida_DeveRetornarIdeaPackInvalid(int slideCount)
    {
        var slides = Enumerable.Range(0, slideCount)
            .Select(i => new ContentIdeaSlide($"Slide {i}", "Direção"))
            .ToList();

        var result = ContentIdea.Create(
            LocalDate,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedCarousel,
            ContentPillar.Authority,
            "Gancho",
            "Ângulo",
            "CTA",
            StrategyId,
            "plan.d30.0",
            visualDirection: null,
            scenes: null,
            slides,
            forbiddenTerms: []);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
    }

    /// <summary>
    /// Feed e Story estático exigem direção visual.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostFormat.FeedImage)]
    [InlineData(OrganicPostFormat.StoryImage)]
    public void Create_ImagemSemDirecaoVisual_DeveRetornarIdeaPackInvalid(OrganicPostFormat format)
    {
        var result = ContentIdea.Create(
            LocalDate,
            OrganicPlatform.Instagram,
            format,
            ContentPillar.Authority,
            "Gancho",
            "Ângulo",
            "CTA",
            StrategyId,
            "plan.d30.0",
            visualDirection: "  ",
            scenes: null,
            slides: null,
            forbiddenTerms: []);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
    }

    /// <summary>
    /// TikTok com Story falha na matriz rede × formato.
    /// </summary>
    [Fact]
    public void Create_TikTokComStory_DeveRetornarFormatNotAllowedOnPlatform()
    {
        var result = ContentIdea.Create(
            LocalDate,
            OrganicPlatform.TikTok,
            OrganicPostFormat.StoryImage,
            ContentPillar.Authority,
            "Gancho",
            "Ângulo",
            "CTA",
            StrategyId,
            "plan.d30.0",
            visualDirection: "Direção",
            scenes: null,
            slides: null,
            forbiddenTerms: []);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.FormatNotAllowedOnPlatform.Code);
    }

    /// <summary>
    /// Termo proibido no gancho deve recusar o pacote.
    /// </summary>
    [Fact]
    public void Create_ComTermoProibido_DeveRetornarIdeaPackInvalid()
    {
        var result = ContentIdea.Create(
            LocalDate,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Sale,
            "Resultado garantido hoje",
            "Ângulo",
            "CTA",
            StrategyId,
            "plan.d30.0",
            visualDirection: "Direção",
            scenes: null,
            slides: null,
            forbiddenTerms: ["garantido"]);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
    }

    /// <summary>
    /// Vídeo com cenas válidas deve nascer aceito.
    /// </summary>
    [Fact]
    public void Create_ReelComCenas_DeveTerSucesso()
    {
        var result = ContentIdea.Create(
            LocalDate,
            OrganicPlatform.Instagram,
            OrganicPostFormat.Reel,
            ContentPillar.Connection,
            "Gancho",
            "Ângulo",
            "CTA",
            StrategyId,
            "funnel.attract",
            visualDirection: null,
            scenes: [new ContentIdeaScene("Abre no produto"), new ContentIdeaScene("Fecha no CTA")],
            slides: null,
            forbiddenTerms: []);

        result.IsSuccess.Should().BeTrue();
        result.Value.Scenes.Should().HaveCount(2);
    }

    /// <summary>
    /// Revisão atualiza gancho e preserva data, rede e formato.
    /// </summary>
    [Fact]
    public void Revise_DeveAtualizarGanchoEPreservarSlot()
    {
        var idea = ContentIdea.Create(
            LocalDate,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Gancho",
            "Ângulo",
            "CTA",
            StrategyId,
            "plan.d30.0",
            "Direção",
            scenes: null,
            slides: null,
            forbiddenTerms: []).Value;

        var result = idea.Revise("Novo gancho", "Ângulo", "CTA", "Direção nova", null, null, []);

        result.IsSuccess.Should().BeTrue();
        idea.Hook.Should().Be("Novo gancho");
        idea.LocalDate.Should().Be(LocalDate);
        idea.Platform.Should().Be(OrganicPlatform.Instagram);
        idea.Format.Should().Be(OrganicPostFormat.FeedImage);
        idea.VisualDirection.Should().Be("Direção nova");
    }

    /// <summary>
    /// Termo proibido na revisão devolve IdeaPackInvalid e mantém o texto anterior.
    /// </summary>
    [Fact]
    public void Revise_ComTermoProibido_DeveRetornarIdeaPackInvalid()
    {
        var idea = ContentIdea.Create(
            LocalDate,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Gancho",
            "Ângulo",
            "CTA",
            StrategyId,
            "plan.d30.0",
            "Direção",
            scenes: null,
            slides: null,
            forbiddenTerms: []).Value;

        var result = idea.Revise("Texto proibido", "Ângulo", "CTA", "Direção", null, null, ["proibido"]);

        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
        idea.Hook.Should().Be("Gancho");
    }

    /// <summary>
    /// Drop e restore alternam o marcador sem mudar o restante da ideia.
    /// </summary>
    [Fact]
    public void MarkDropped_ERestore_DevemAlternarDropped()
    {
        var idea = ContentIdea.Create(
            LocalDate,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Gancho",
            "Ângulo",
            "CTA",
            StrategyId,
            "plan.d30.0",
            "Direção",
            scenes: null,
            slides: null,
            forbiddenTerms: []).Value;

        idea.MarkDropped();
        idea.Dropped.Should().BeTrue();
        idea.Restore();
        idea.Dropped.Should().BeFalse();
        idea.Hook.Should().Be("Gancho");
    }
}
