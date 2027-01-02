using FluentAssertions;
using SocialPublishing.Application.Planning.Videos;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Application;

/// <summary>
/// Testes de montagem do brief de vídeo orgânico.
/// </summary>
public sealed class VideoBriefBuilderTests
{
    private const string SaoPauloTimeZone = "America/Sao_Paulo";

    /// <summary>
    /// Reel com ideia aprovada inclui cenas, CTA, duração 15 s e proporção 9:16, sem hashtags.
    /// </summary>
    [Fact]
    public void Build_ReelComIdeia_DeveMontarCenasCtaDuracaoEProporcao()
    {
        var brandVoice = SeedBrandVoice(primaryColor: "#112233");
        var post = SeedApprovedPost(OrganicPlatform.Instagram, OrganicPostFormat.Reel, "Corpo do reel\n#marca #nicho");
        var idea = SeedVideoIdea(OrganicPlatform.Instagram, OrganicPostFormat.Reel);

        var built = VideoBriefBuilder.Build(brandVoice, post, idea);

        built.IsSuccess.Should().BeTrue();
        built.Value.AspectRatio.Should().Be(VideoBriefBuilder.VerticalAspectRatio);
        built.Value.DurationSeconds.Should().Be(VideoDurationLimits.DefaultSeconds);
        built.Value.CaptionBody.Should().Be("Corpo do reel");
        built.Value.Cta.Should().Be("Agende uma demo");
        built.Value.Scenes.Should().Equal("Abre no produto", "Fecha no CTA");
        var prompt = built.Value.ToPromptText();
        prompt.Should().Contain("Abre no produto");
        prompt.Should().Contain("Fecha no CTA");
        prompt.Should().Contain("Agende uma demo");
        prompt.Should().Contain("primária #112233");
        prompt.Should().Contain("pessoa real identificável");
        prompt.Should().NotContain("#marca");
        prompt.Should().Contain("Não grave texto de legenda queimada no vídeo.");
    }

    /// <summary>
    /// Story em vídeo usa o mesmo teto de 15 segundos e 9:16.
    /// </summary>
    [Fact]
    public void Build_StoryVideo_DeveUsarQuinzeSegundosE916()
    {
        var brandVoice = SeedBrandVoice();
        var post = SeedApprovedPost(OrganicPlatform.Instagram, OrganicPostFormat.StoryVideo, "Story");
        var idea = SeedVideoIdea(OrganicPlatform.Instagram, OrganicPostFormat.StoryVideo);

        var built = VideoBriefBuilder.Build(brandVoice, post, idea);

        built.IsSuccess.Should().BeTrue();
        built.Value.DurationSeconds.Should().Be(15);
        built.Value.AspectRatio.Should().Be("9:16");
        built.Value.Format.Should().Be(OrganicPostFormat.StoryVideo);
    }

    /// <summary>
    /// Post de planner sem ideia monta o brief pela legenda.
    /// </summary>
    [Fact]
    public void Build_SemIdeia_DeveUsarLegendaDoPost()
    {
        var brandVoice = SeedBrandVoice();
        var post = SeedApprovedPost(OrganicPlatform.TikTok, OrganicPostFormat.TikTokVideo, "Legenda do planner\n#tag");

        var built = VideoBriefBuilder.Build(brandVoice, post, idea: null);

        built.IsSuccess.Should().BeTrue();
        built.Value.CaptionBody.Should().Be("Legenda do planner");
        built.Value.Scenes.Should().BeEmpty();
        built.Value.ToPromptText().Should().Contain("Legenda do planner");
        built.Value.ToPromptText().Should().NotContain("#tag");
    }

    /// <summary>
    /// Formatos de imagem recusam geração de vídeo.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostFormat.FeedImage)]
    [InlineData(OrganicPostFormat.FeedCarousel)]
    [InlineData(OrganicPostFormat.StoryImage)]
    public void Build_FormatoDeImagem_DeveRetornarVideoGenerationFormatUnsupported(OrganicPostFormat format)
    {
        var brandVoice = SeedBrandVoice();
        var post = SeedApprovedPost(OrganicPlatform.Instagram, format, "Imagem");

        var built = VideoBriefBuilder.Build(brandVoice, post, idea: null);

        built.IsFailure.Should().BeTrue();
        built.Error.Code.Should().Be(SocialErrors.VideoGenerationFormatUnsupported.Code);
    }

    private static BrandVoiceProfile SeedBrandVoice(string? primaryColor = null)
    {
        var result = BrandVoiceProfile.Create(
            Guid.NewGuid(),
            "Tom",
            "Persona",
            [],
            [],
            EmojiPolicy.Sparingly,
            hashtagLimit: 20,
            authorityWeight: 40,
            saleWeight: 20,
            connectionWeight: 25,
            socialProofWeight: 15,
            languageCode: "pt-BR",
            businessSummary: "Resumo",
            targetAudience: "Público",
            mainOffer: "Oferta X",
            differentiators: null,
            primaryColor: primaryColor,
            secondaryColor: null,
            accentColor: null);

        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }

    private static OrganicPost SeedApprovedPost(
        OrganicPlatform platform,
        OrganicPostFormat format,
        string caption)
    {
        var create = OrganicPost.CreateEditorialDraft(
            Guid.NewGuid(),
            Guid.Empty,
            platform,
            format,
            ContentPillar.Authority,
            caption,
            new DateTime(2026, 11, 10, 10, 0, 0),
            SaoPauloTimeZone);

        create.IsSuccess.Should().BeTrue();
        var post = create.Value;
        post.SubmitForApproval().IsSuccess.Should().BeTrue();
        post.Approve().IsSuccess.Should().BeTrue();
        return post;
    }

    private static ContentIdea SeedVideoIdea(OrganicPlatform platform, OrganicPostFormat format)
    {
        var created = ContentIdea.Create(
            new DateOnly(2026, 11, 10),
            platform,
            format,
            ContentPillar.Authority,
            "Gancho",
            "Ângulo",
            "Agende uma demo",
            Guid.NewGuid(),
            "plan.d30.0",
            visualDirection: null,
            scenes:
            [
                new ContentIdeaScene("Abre no produto"),
                new ContentIdeaScene("Fecha no CTA"),
            ],
            slides: null,
            forbiddenTerms: []);
        created.IsSuccess.Should().BeTrue();
        return created.Value;
    }
}
