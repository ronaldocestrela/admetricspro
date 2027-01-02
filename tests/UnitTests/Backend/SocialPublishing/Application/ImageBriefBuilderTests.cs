using FluentAssertions;
using SocialPublishing.Application.Planning.Images;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Application;

/// <summary>
/// Testes de montagem do brief de imagem social.
/// </summary>
public sealed class ImageBriefBuilderTests
{
    private const string SaoPauloTimeZone = "America/Sao_Paulo";

    /// <summary>
    /// Brief do Instagram deve pedir proporção 4:5 e incluir legenda sem hashtags.
    /// </summary>
    [Fact]
    public void Build_Instagram_DeveUsarProporcao45ESemHashtags()
    {
        var brandVoice = SeedBrandVoice(primaryColor: "#112233");
        var post = SeedApprovedPost(OrganicPlatform.Instagram, "Corpo do post\n#marca #nicho");

        var brief = ImageBriefBuilder.Build(brandVoice, post, "1K", null);
        var prompt = brief.ToPromptText();

        brief.AspectRatio.Should().Be(ImageBriefBuilder.InstagramFeedAspectRatio);
        brief.CaptionBody.Should().Be("Corpo do post");
        prompt.Should().Contain("Corpo do post");
        prompt.Should().Contain("primária #112233");
        prompt.Should().NotContain("#marca");
    }

    /// <summary>
    /// Brief não deve inventar oferta ausente.
    /// </summary>
    [Fact]
    public void Build_SemOferta_NaoDeveInventarOfertaNoPrompt()
    {
        var brandVoice = SeedBrandVoice(mainOffer: null);
        var post = SeedApprovedPost(OrganicPlatform.FacebookPage, "Texto");

        var prompt = ImageBriefBuilder.Build(brandVoice, post, "1K", null).ToPromptText();

        prompt.Should().NotContain("Oferta principal:");

        var brief = ImageBriefBuilder.Build(brandVoice, post, "1K", null);
        brief.AspectRatio.Should().Be(ImageBriefBuilder.FacebookFeedAspectRatio);
    }

    /// <summary>
    /// Brief com logo de referência deve orientar o modelo a usar a imagem anexada.
    /// </summary>
    [Fact]
    public void Build_ComLogoReference_DeveInstruirUsoDaImagem()
    {
        var brandVoice = SeedBrandVoice();
        var post = SeedApprovedPost(OrganicPlatform.Instagram, "Texto");
        var logoBytes = new byte[] { 1, 2, 3 };

        var brief = ImageBriefBuilder.Build(brandVoice, post, "1K", null, logoBytes, "image/png");
        var prompt = brief.ToPromptText();

        brief.HasLogoReference.Should().BeTrue();
        prompt.Should().Contain("imagem de referência anexada");
        prompt.Should().NotContain("Não invente logotipo, oferta");
    }

    /// <summary>
    /// Carrossel do Instagram gera um brief por slide na proporção 4:5, com a direção daquele slide.
    /// </summary>
    [Fact]
    public void BuildMany_FeedCarouselInstagram_DeveGerarUmBriefPorSlideEm45()
    {
        var brandVoice = SeedBrandVoice(primaryColor: "#112233");
        var post = SeedApprovedPost(OrganicPlatform.Instagram, "Corpo do carrossel\n#marca", OrganicPostFormat.FeedCarousel);
        var idea = SeedCarouselIdea();

        var built = ImageBriefBuilder.BuildMany(brandVoice, post, "1K", idea, optionalDirection: "ignorar");

        built.IsSuccess.Should().BeTrue();
        built.Value.Should().HaveCount(2);
        built.Value[0].AspectRatio.Should().Be(ImageBriefBuilder.InstagramFeedAspectRatio);
        built.Value[1].AspectRatio.Should().Be(ImageBriefBuilder.InstagramFeedAspectRatio);
        built.Value[0].ToPromptText().Should().Contain("Capa");
        built.Value[0].ToPromptText().Should().Contain("Produto em fundo claro");
        built.Value[1].ToPromptText().Should().Contain("Prova");
        built.Value[0].ToPromptText().Should().Contain("primária #112233");
        built.Value[0].ToPromptText().Should().NotContain("#marca");
        built.Value[0].OptionalDirection.Should().NotBe("ignorar");
    }

    /// <summary>
    /// Carrossel da Facebook Page usa a mesma proporção 1:1 do feed.
    /// </summary>
    [Fact]
    public void BuildMany_FeedCarouselFacebook_DeveUsarProporcao11()
    {
        var brandVoice = SeedBrandVoice();
        var post = SeedApprovedPost(OrganicPlatform.FacebookPage, "Texto", OrganicPostFormat.FeedCarousel);
        var idea = SeedCarouselIdea(OrganicPlatform.FacebookPage);

        var built = ImageBriefBuilder.BuildMany(brandVoice, post, "1K", idea, optionalDirection: null);

        built.IsSuccess.Should().BeTrue();
        built.Value.Should().OnlyContain(brief => brief.AspectRatio == ImageBriefBuilder.FacebookFeedAspectRatio);
    }

    /// <summary>
    /// Story estático pede proporção 9:16 e a direção visual da ideia.
    /// </summary>
    [Fact]
    public void BuildMany_StoryImage_DeveUsarProporcao916()
    {
        var brandVoice = SeedBrandVoice();
        var post = SeedApprovedPost(OrganicPlatform.Instagram, "Story aprovado", OrganicPostFormat.StoryImage);
        var idea = SeedStoryIdea();

        var built = ImageBriefBuilder.BuildMany(brandVoice, post, "1K", idea, optionalDirection: null);

        built.IsSuccess.Should().BeTrue();
        built.Value.Should().ContainSingle();
        built.Value[0].AspectRatio.Should().Be(ImageBriefBuilder.StoryAspectRatio);
        built.Value[0].ToPromptText().Should().Contain("Texto curto no terço superior");
        built.Value[0].ToPromptText().Should().Contain("Story");
    }

    /// <summary>
    /// Formatos de vídeo recusam geração de imagem.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostFormat.Reel)]
    [InlineData(OrganicPostFormat.TikTokVideo)]
    [InlineData(OrganicPostFormat.StoryVideo)]
    public void BuildMany_FormatoDeVideo_DeveRetornarImageGenerationFormatUnsupported(OrganicPostFormat format)
    {
        var brandVoice = SeedBrandVoice();
        var platform = format == OrganicPostFormat.TikTokVideo ? OrganicPlatform.TikTok : OrganicPlatform.Instagram;
        var post = SeedApprovedPost(platform, "Vídeo", format);

        var built = ImageBriefBuilder.BuildMany(brandVoice, post, "1K", idea: null, optionalDirection: null);

        built.IsFailure.Should().BeTrue();
        built.Error.Code.Should().Be(SocialErrors.ImageGenerationFormatUnsupported.Code);
    }

    private static BrandVoiceProfile SeedBrandVoice(
        string? primaryColor = null,
        string? mainOffer = "Oferta X")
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
            mainOffer: mainOffer,
            differentiators: null,
            primaryColor: primaryColor,
            secondaryColor: null,
            accentColor: null);

        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }

    private static OrganicPost SeedApprovedPost(
        OrganicPlatform platform,
        string caption,
        OrganicPostFormat format = OrganicPostFormat.FeedImage)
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

    private static ContentIdea SeedCarouselIdea(OrganicPlatform platform = OrganicPlatform.Instagram)
    {
        var created = ContentIdea.Create(
            new DateOnly(2026, 11, 10),
            platform,
            OrganicPostFormat.FeedCarousel,
            ContentPillar.Authority,
            "Gancho",
            "Ângulo",
            "CTA",
            Guid.NewGuid(),
            "plan.d30.0",
            visualDirection: null,
            scenes: null,
            slides:
            [
                new ContentIdeaSlide("Capa", "Produto em fundo claro"),
                new ContentIdeaSlide("Prova", "Depoimento em card"),
            ],
            forbiddenTerms: []);
        created.IsSuccess.Should().BeTrue();
        return created.Value;
    }

    private static ContentIdea SeedStoryIdea()
    {
        var created = ContentIdea.Create(
            new DateOnly(2026, 11, 10),
            OrganicPlatform.Instagram,
            OrganicPostFormat.StoryImage,
            ContentPillar.Authority,
            "Gancho",
            "Ângulo",
            "CTA",
            Guid.NewGuid(),
            "plan.d30.0",
            visualDirection: "Texto curto no terço superior",
            scenes: null,
            slides: null,
            forbiddenTerms: []);
        created.IsSuccess.Should().BeTrue();
        return created.Value;
    }
}