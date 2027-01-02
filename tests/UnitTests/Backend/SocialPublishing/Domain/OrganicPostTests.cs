using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Domain;

/// <summary>
/// Testes unitários do agregado <see cref="OrganicPost"/>.
/// </summary>
public sealed class OrganicPostTests
{
    private const string SaoPauloTimeZone = "America/Sao_Paulo";

    /// <summary>
    /// Valida que a criação inicializa em Draft.
    /// </summary>
    [Fact]
    public void Create_ComDadosValidos_DeveIniciarEmDraft()
    {
        var result = CreateDraftPost();

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(OrganicPostStatus.Draft);
        result.Value.ScheduledAtUtc.Kind.Should().Be(DateTimeKind.Utc);
    }

    /// <summary>
    /// Valida teto de legenda por rede.
    /// </summary>
    [Theory]
    [InlineData(OrganicPlatform.Instagram)]
    [InlineData(OrganicPlatform.FacebookPage)]
    [InlineData(OrganicPlatform.TikTok)]
    public void Create_ComLegendaAcimaDoTeto_DeveRetornarCaptionTooLong(OrganicPlatform platform)
    {
        var limit = CaptionLimits.GetMaxLength(platform);
        var caption = new string('x', limit + 1);

        var result = OrganicPost.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            platform,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            caption,
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.CaptionTooLong.Code);
    }

    /// <summary>
    /// Valida quantidade de itens do carrossel.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(11)]
    public void Create_CarrosselComContagemInvalida_DeveRetornarCarouselItemCountInvalid(int itemCount)
    {
        var media = Enumerable.Range(0, itemCount)
            .Select(i => (1080, 1080, i))
            .ToList();

        var result = OrganicPost.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedCarousel,
            ContentPillar.Connection,
            "Legenda",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone,
            media);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.CarouselItemCountInvalid.Code);
    }

    /// <summary>
    /// Valida limites válidos do carrossel.
    /// </summary>
    [Theory]
    [InlineData(2)]
    [InlineData(10)]
    public void Create_CarrosselComContagemValida_DeveTerSucesso(int itemCount)
    {
        var media = Enumerable.Range(0, itemCount)
            .Select(i => (1080, 1080, i))
            .ToList();

        var result = OrganicPost.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedCarousel,
            ContentPillar.Connection,
            "Legenda",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone,
            media);

        result.IsSuccess.Should().BeTrue();
        result.Value.Media.Should().HaveCount(itemCount);
    }

    /// <summary>
    /// Rascunho editorial permite Reel sem mídia; Create completo continua exigindo vídeo 9:16.
    /// </summary>
    [Fact]
    public void CreateEditorialDraft_ReelSemMidia_DeveIniciarEmDraftComMidiaVazia()
    {
        var result = OrganicPost.CreateEditorialDraft(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.Reel,
            ContentPillar.Sale,
            "Gancho curto",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(OrganicPostStatus.Draft);
        result.Value.Media.Should().BeEmpty();
    }

    /// <summary>
    /// Rascunho editorial pode nascer sem conexão; a conta é exigida só na publicação.
    /// </summary>
    [Fact]
    public void CreateEditorialDraft_SemConexao_DeveIniciarEmDraft()
    {
        var result = OrganicPost.CreateEditorialDraft(
            Guid.NewGuid(),
            Guid.Empty,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Legenda gerada",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone);

        result.IsSuccess.Should().BeTrue();
        result.Value.ConnectionId.Should().Be(Guid.Empty);
        result.Value.Status.Should().Be(OrganicPostStatus.Draft);
    }

    /// <summary>
    /// Valida proporção 9:16 para Reels e TikTok.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostFormat.Reel)]
    [InlineData(OrganicPostFormat.TikTokVideo)]
    public void Create_VideoVerticalSemMidiaOuProporcaoInvalida_DeveRetornarMediaAspectInvalid(OrganicPostFormat format)
    {
        var platform = format == OrganicPostFormat.TikTokVideo
            ? OrganicPlatform.TikTok
            : OrganicPlatform.Instagram;

        var withoutMedia = OrganicPost.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            platform,
            format,
            ContentPillar.Sale,
            "Hook",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone);

        withoutMedia.IsFailure.Should().BeTrue();
        withoutMedia.Error.Code.Should().Be(SocialErrors.MediaAspectInvalid.Code);

        var wrongRatio = OrganicPost.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            platform,
            format,
            ContentPillar.Sale,
            "Hook",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone,
            [(1920, 1080, 0)]);

        wrongRatio.IsFailure.Should().BeTrue();
        wrongRatio.Error.Code.Should().Be(SocialErrors.MediaAspectInvalid.Code);
    }

    /// <summary>
    /// Valida mídia 1080x1920 aceita para formato vertical.
    /// </summary>
    [Fact]
    public void Create_ReelComProporcao916_DeveTerSucesso()
    {
        var result = OrganicPost.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.Reel,
            ContentPillar.Authority,
            "Reel",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone,
            [(1080, 1920, 0)]);

        result.IsSuccess.Should().BeTrue();
    }

    /// <summary>
    /// Story aceita mídia 9:16 com a mesma tolerância já usada em Reel.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostFormat.StoryImage)]
    [InlineData(OrganicPostFormat.StoryVideo)]
    public void Create_StoryComProporcao916_DeveTerSucesso(OrganicPostFormat format)
    {
        var result = OrganicPost.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            format,
            ContentPillar.Authority,
            "Story",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone,
            [(1080, 1920, 0)]);

        result.IsSuccess.Should().BeTrue();
        result.Value.Format.Should().Be(format);
        result.Value.Media.Should().ContainSingle();
    }

    /// <summary>
    /// Story rejeita proporção diferente de 9:16.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostFormat.StoryImage, 1080, 1080)]
    [InlineData(OrganicPostFormat.StoryImage, 1080, 1350)]
    [InlineData(OrganicPostFormat.StoryVideo, 1080, 1080)]
    [InlineData(OrganicPostFormat.StoryVideo, 1920, 1080)]
    public void Create_StoryComProporcaoInvalida_DeveRetornarMediaAspectInvalid(
        OrganicPostFormat format,
        int width,
        int height)
    {
        var result = OrganicPost.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            format,
            ContentPillar.Sale,
            "Story",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone,
            [(width, height, 0)]);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.MediaAspectInvalid.Code);
    }

    /// <summary>
    /// Create de StoryVideo sem mídia segue o precedente de Reel.
    /// </summary>
    [Fact]
    public void Create_StoryVideoSemMidia_DeveRetornarMediaAspectInvalid()
    {
        var result = OrganicPost.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.StoryVideo,
            ContentPillar.Sale,
            "Story",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.MediaAspectInvalid.Code);
    }

    /// <summary>
    /// Legenda de Story acima de 250 caracteres é recusada; 250 caracteres passam.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostFormat.StoryImage)]
    [InlineData(OrganicPostFormat.StoryVideo)]
    public void Create_StoryComLegendaAcimaDoTeto_DeveRetornarCaptionTooLong(OrganicPostFormat format)
    {
        CaptionLimits.Story.Should().Be(250);
        CaptionLimits.GetMaxLength(OrganicPlatform.Instagram, format).Should().Be(CaptionLimits.Story);

        var overLimit = OrganicPost.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            format,
            ContentPillar.Connection,
            new string('x', CaptionLimits.Story + 1),
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone,
            [(1080, 1920, 0)]);

        overLimit.IsFailure.Should().BeTrue();
        overLimit.Error.Code.Should().Be(SocialErrors.CaptionTooLong.Code);

        var atLimit = OrganicPost.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            format,
            ContentPillar.Connection,
            new string('x', CaptionLimits.Story),
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone,
            [(1080, 1920, 0)]);

        atLimit.IsSuccess.Should().BeTrue();
    }

    /// <summary>
    /// Feed continua aceitando legenda até o teto da rede, acima do teto de Story.
    /// </summary>
    [Fact]
    public void Create_FeedImageComLegendaAcimaDoTetoDeStory_DeveTerSucesso()
    {
        var caption = new string('x', CaptionLimits.Story + 1);

        var result = OrganicPost.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            caption,
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone);

        result.IsSuccess.Should().BeTrue();
        CaptionLimits.GetMaxLength(OrganicPlatform.Instagram, OrganicPostFormat.FeedImage)
            .Should().Be(CaptionLimits.Instagram);
    }

    /// <summary>
    /// Rascunho editorial permite Story sem mídia, no mesmo precedente de Reel.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostFormat.StoryImage)]
    [InlineData(OrganicPostFormat.StoryVideo)]
    public void CreateEditorialDraft_StorySemMidia_DeveIniciarEmDraftComMidiaVazia(OrganicPostFormat format)
    {
        var result = OrganicPost.CreateEditorialDraft(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            format,
            ContentPillar.Sale,
            "Gancho de Story",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(OrganicPostStatus.Draft);
        result.Value.Format.Should().Be(format);
        result.Value.Media.Should().BeEmpty();
    }

    /// <summary>
    /// Revisão de legenda de Story respeita o teto de 250 caracteres.
    /// </summary>
    [Fact]
    public void ReviseCaption_StoryAcimaDoTeto_DeveRetornarCaptionTooLong()
    {
        var post = OrganicPost.CreateEditorialDraft(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.StoryImage,
            ContentPillar.Authority,
            "Story",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone).Value;

        post.ReviseCaption(new string('x', CaptionLimits.Story + 1))
            .Error.Code.Should().Be(SocialErrors.CaptionTooLong.Code);
        post.ReviseCaption(new string('x', CaptionLimits.Story)).IsSuccess.Should().BeTrue();
    }

    /// <summary>
    /// Combinações ilegais de rede e formato falham na criação do post.
    /// </summary>
    [Theory]
    [InlineData(OrganicPlatform.TikTok, OrganicPostFormat.StoryImage)]
    [InlineData(OrganicPlatform.TikTok, OrganicPostFormat.StoryVideo)]
    [InlineData(OrganicPlatform.FacebookPage, OrganicPostFormat.Reel)]
    [InlineData(OrganicPlatform.TikTok, OrganicPostFormat.Reel)]
    [InlineData(OrganicPlatform.Instagram, OrganicPostFormat.TikTokVideo)]
    [InlineData(OrganicPlatform.FacebookPage, OrganicPostFormat.TikTokVideo)]
    [InlineData(OrganicPlatform.TikTok, OrganicPostFormat.FeedCarousel)]
    public void Create_ComRedeEFormatoIncompativeis_DeveRetornarFormatNotAllowedOnPlatform(
        OrganicPlatform platform,
        OrganicPostFormat format)
    {
        var media = format is OrganicPostFormat.FeedCarousel
            ? new List<(int, int, int)> { (1080, 1080, 0), (1080, 1080, 1) }
            : [(1080, 1920, 0)];

        var create = OrganicPost.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            platform,
            format,
            ContentPillar.Authority,
            "Legenda",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone,
            media);

        create.IsFailure.Should().BeTrue();
        create.Error.Code.Should().Be(SocialErrors.FormatNotAllowedOnPlatform.Code);

        var draft = OrganicPost.CreateEditorialDraft(
            Guid.NewGuid(),
            Guid.NewGuid(),
            platform,
            format,
            ContentPillar.Authority,
            "Legenda",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone);

        draft.IsFailure.Should().BeTrue();
        draft.Error.Code.Should().Be(SocialErrors.FormatNotAllowedOnPlatform.Code);
    }

    /// <summary>
    /// Combinações legais da matriz rede × formato são aceitas no rascunho editorial.
    /// </summary>
    [Theory]
    [InlineData(OrganicPlatform.Instagram, OrganicPostFormat.StoryImage)]
    [InlineData(OrganicPlatform.FacebookPage, OrganicPostFormat.StoryImage)]
    [InlineData(OrganicPlatform.Instagram, OrganicPostFormat.StoryVideo)]
    [InlineData(OrganicPlatform.FacebookPage, OrganicPostFormat.StoryVideo)]
    [InlineData(OrganicPlatform.Instagram, OrganicPostFormat.Reel)]
    [InlineData(OrganicPlatform.TikTok, OrganicPostFormat.TikTokVideo)]
    [InlineData(OrganicPlatform.Instagram, OrganicPostFormat.FeedCarousel)]
    [InlineData(OrganicPlatform.FacebookPage, OrganicPostFormat.FeedCarousel)]
    [InlineData(OrganicPlatform.TikTok, OrganicPostFormat.FeedImage)]
    public void CreateEditorialDraft_ComRedeEFormatoCompativeis_DeveTerSucesso(
        OrganicPlatform platform,
        OrganicPostFormat format)
    {
        var result = OrganicPost.CreateEditorialDraft(
            Guid.NewGuid(),
            Guid.NewGuid(),
            platform,
            format,
            ContentPillar.Connection,
            "Legenda",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone);

        result.IsSuccess.Should().BeTrue();
        result.Value.Platform.Should().Be(platform);
        result.Value.Format.Should().Be(format);
    }

    /// <summary>
    /// Post aprovado em FeedImage aceita substituição de mídia gerada.
    /// </summary>
    [Fact]
    public void ReplaceGeneratedImage_EmApprovedFeedImage_DeveAnexarMidiaUnica()
    {
        var post = CreateDraftPost().Value;
        post.SubmitForApproval().IsSuccess.Should().BeTrue();
        post.Approve().IsSuccess.Should().BeTrue();

        var replace = post.ReplaceGeneratedImage(
            "organic-media/durable/key.png",
            "image/png",
            1080,
            1350);

        replace.IsSuccess.Should().BeTrue();
        post.Media.Should().ContainSingle();
        post.Media[0].ObjectKey.Should().Be("organic-media/durable/key.png");
        post.Media[0].AspectLabel.Should().Be(AspectRatioRules.Label45);
    }

    /// <summary>
    /// Substituição de mídia fora de Approved retorna InvalidTransition.
    /// </summary>
    [Fact]
    public void ReplaceGeneratedImage_ForaDeApproved_DeveRetornarInvalidTransition()
    {
        var post = CreateDraftPost().Value;

        post.ReplaceGeneratedImage("key.png", "image/png", 1080, 1080)
            .Error.Code.Should().Be(SocialErrors.InvalidTransition.Code);
    }

    /// <summary>
    /// Substituição de mídia em formato não suportado retorna erro dedicado.
    /// </summary>
    [Fact]
    public void ReplaceGeneratedImage_EmReel_DeveRetornarImageGenerationFormatUnsupported()
    {
        var post = OrganicPost.CreateEditorialDraft(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.Reel,
            ContentPillar.Authority,
            "Legenda",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone).Value;

        post.SubmitForApproval().IsSuccess.Should().BeTrue();
        post.Approve().IsSuccess.Should().BeTrue();

        post.ReplaceGeneratedImage("key.png", "image/png", 1080, 1920)
            .Error.Code.Should().Be(SocialErrors.ImageGenerationFormatUnsupported.Code);
    }

    /// <summary>
    /// Post materializado em Draft com ideia aceita vai a Approved sem portal.
    /// </summary>
    [Fact]
    public void AcceptMaterializedIdea_EmDraftComIdeaId_DeveIrParaApproved()
    {
        var post = OrganicPost.CreateEditorialDraft(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Legenda da ideia",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone,
            Guid.NewGuid()).Value;

        var accepted = post.AcceptMaterializedIdea();

        accepted.IsSuccess.Should().BeTrue();
        post.Status.Should().Be(OrganicPostStatus.Approved);
    }

    /// <summary>
    /// Aceite sem ideia de origem falha.
    /// </summary>
    [Fact]
    public void AcceptMaterializedIdea_SemIdeaId_DeveRetornarIdeaNotApproved()
    {
        var post = CreateDraftPost().Value;

        post.AcceptMaterializedIdea().Error.Code.Should().Be(SocialErrors.IdeaNotApproved.Code);
        post.Status.Should().Be(OrganicPostStatus.Draft);
    }

    /// <summary>
    /// Aceite já em Approved é idempotente.
    /// </summary>
    [Fact]
    public void AcceptMaterializedIdea_JaApproved_DevePermanecerApproved()
    {
        var post = OrganicPost.CreateEditorialDraft(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedCarousel,
            ContentPillar.Authority,
            "Legenda",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone,
            Guid.NewGuid()).Value;
        post.AcceptMaterializedIdea().IsSuccess.Should().BeTrue();

        post.AcceptMaterializedIdea().IsSuccess.Should().BeTrue();
        post.Status.Should().Be(OrganicPostStatus.Approved);
    }

    /// <summary>
    /// Story estático aprovado aceita imagem gerada 9:16.
    /// </summary>
    [Fact]
    public void ReplaceGeneratedImage_EmApprovedStoryImage_DeveAnexarMidia916()
    {
        var post = OrganicPost.CreateEditorialDraft(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.StoryImage,
            ContentPillar.Authority,
            "Story",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone).Value;
        post.SubmitForApproval().IsSuccess.Should().BeTrue();
        post.Approve().IsSuccess.Should().BeTrue();

        var replace = post.ReplaceGeneratedImage("story.png", "image/png", 1080, 1920);

        replace.IsSuccess.Should().BeTrue();
        post.Media.Should().ContainSingle();
        post.Media[0].AspectLabel.Should().Be(AspectRatioRules.Label916);
    }

    /// <summary>
    /// Carrossel aprovado substitui a coleção inteira quando há de 2 a 10 slides.
    /// </summary>
    [Fact]
    public void ReplaceGeneratedCarousel_ComDoisSlides_DeveAnexarColecaoOrdenada()
    {
        var post = SeedApprovedCarousel();

        var replace = post.ReplaceGeneratedCarousel(
        [
            new GeneratedCarouselSlide("slide-0.png", "image/png", 1080, 1350, Guid.NewGuid()),
            new GeneratedCarouselSlide("slide-1.png", "image/png", 1080, 1350, Guid.NewGuid()),
        ]);

        replace.IsSuccess.Should().BeTrue();
        post.Media.Should().HaveCount(2);
        post.Media[0].SortOrder.Should().Be(0);
        post.Media[1].SortOrder.Should().Be(1);
        post.Media[0].ObjectKey.Should().Be("slide-0.png");
    }

    /// <summary>
    /// A coleção pública de mídia permanece ordenada por SortOrder mesmo após materialização fora de ordem.
    /// </summary>
    [Fact]
    public void Media_AposMaterializacaoForaDeOrdem_DeveExporSlidesPorSortOrder()
    {
        var post = SeedApprovedCarousel();
        post.ReplaceGeneratedCarousel(
        [
            new GeneratedCarouselSlide("slide-0.png", "image/png", 1080, 1350, Guid.NewGuid()),
            new GeneratedCarouselSlide("slide-1.png", "image/png", 1080, 1350, Guid.NewGuid()),
        ]).IsSuccess.Should().BeTrue();

        var mediaField = typeof(OrganicPost).GetField(
            "_media",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var persisted = (List<OrganicMediaAsset>)mediaField!.GetValue(post)!;
        persisted.Reverse();

        post.Media.Should().HaveCount(2);
        post.Media[0].SortOrder.Should().Be(0);
        post.Media[1].SortOrder.Should().Be(1);
        post.Media[0].ObjectKey.Should().Be("slide-0.png");
        post.Media[1].ObjectKey.Should().Be("slide-1.png");
    }

    /// <summary>
    /// Carrossel com menos de 2 slides recusa a troca da coleção.
    /// </summary>
    [Fact]
    public void ReplaceGeneratedCarousel_ComUmSlide_DeveRetornarCarouselSlideCountInvalid()
    {
        var post = SeedApprovedCarousel();

        post.ReplaceGeneratedCarousel(
            [new GeneratedCarouselSlide("slide-0.png", "image/png", 1080, 1350, Guid.NewGuid())])
            .Error.Code.Should().Be(SocialErrors.CarouselSlideCountInvalid.Code);
        post.Media.Should().BeEmpty();
    }

    /// <summary>
    /// Carrossel recusa misturar vídeo na coleção gerada.
    /// </summary>
    [Fact]
    public void ReplaceGeneratedCarousel_ComVideo_DeveRetornarMediaMimeInvalid()
    {
        var post = SeedApprovedCarousel();

        post.ReplaceGeneratedCarousel(
        [
            new GeneratedCarouselSlide("slide-0.mp4", "video/mp4", 1080, 1350, Guid.NewGuid()),
            new GeneratedCarouselSlide("slide-1.png", "image/png", 1080, 1350, Guid.NewGuid()),
        ]).Error.Code.Should().Be(SocialErrors.MediaMimeInvalid.Code);
    }

    /// <summary>
    /// Valida transições ilegais retornam InvalidTransition.
    /// </summary>
    [Fact]
    public void TransicoesIlegais_DevemRetornarInvalidTransition()
    {
        var post = CreateDraftPost().Value;

        post.Approve().Error.Code.Should().Be(SocialErrors.InvalidTransition.Code);
        post.Schedule().Error.Code.Should().Be(SocialErrors.InvalidTransition.Code);
        post.MarkPublishing().Error.Code.Should().Be(SocialErrors.InvalidTransition.Code);
        post.MarkPublished("ext-1").Error.Code.Should().Be(SocialErrors.InvalidTransition.Code);
    }

    /// <summary>
    /// Valida caminho legal de transições até Published.
    /// </summary>
    [Fact]
    public void TransicoesLegais_DevemConcluirEmPublished()
    {
        var post = CreateDraftPost().Value;

        post.SubmitForApproval().IsSuccess.Should().BeTrue();
        post.Approve().IsSuccess.Should().BeTrue();
        post.Schedule().IsSuccess.Should().BeTrue();
        post.MarkPublishing().IsSuccess.Should().BeTrue();
        post.MarkPublished("17841400000000000").IsSuccess.Should().BeTrue();
        post.Status.Should().Be(OrganicPostStatus.Published);
        post.PublishedExternalId.Should().Be("17841400000000000");
    }

    /// <summary>
    /// Valida retorno de Publishing para Scheduled após rate limit.
    /// </summary>
    [Fact]
    public void ReturnToScheduled_DePublishing_DeveVoltarParaScheduled()
    {
        var post = CreateDraftPost().Value;
        post.SubmitForApproval().IsSuccess.Should().BeTrue();
        post.Approve().IsSuccess.Should().BeTrue();
        post.Schedule().IsSuccess.Should().BeTrue();
        post.MarkPublishing().IsSuccess.Should().BeTrue();
        post.ReturnToScheduled().IsSuccess.Should().BeTrue();
        post.Status.Should().Be(OrganicPostStatus.Scheduled);
    }

    /// <summary>
    /// Valida reagendamento bloqueado em Published.
    /// </summary>
    [Fact]
    public void Reschedule_EmPublished_DeveRetornarSlotNotReschedulable()
    {
        var post = CreateDraftPost().Value;
        post.SubmitForApproval().IsSuccess.Should().BeTrue();
        post.Approve().IsSuccess.Should().BeTrue();
        post.Schedule().IsSuccess.Should().BeTrue();
        post.MarkPublishing().IsSuccess.Should().BeTrue();
        post.MarkPublished("17841400000000000").IsSuccess.Should().BeTrue();

        var reschedule = RescheduleUtc(post, new DateTime(2026, 7, 1, 18, 0, 0, DateTimeKind.Utc));

        reschedule.IsFailure.Should().BeTrue();
        reschedule.Error.Code.Should().Be(SocialErrors.SlotNotReschedulable.Code);
    }

    /// <summary>
    /// Valida reagendamento bloqueado em Publishing e Cancelled.
    /// </summary>
    [Fact]
    public void Reschedule_EmPublishingECancelled_DeveRetornarSlotNotReschedulable()
    {
        var publishing = CreateDraftPost().Value;
        publishing.SubmitForApproval().IsSuccess.Should().BeTrue();
        publishing.Approve().IsSuccess.Should().BeTrue();
        publishing.Schedule().IsSuccess.Should().BeTrue();
        publishing.MarkPublishing().IsSuccess.Should().BeTrue();

        RescheduleUtc(publishing, new DateTime(2026, 7, 1, 18, 0, 0, DateTimeKind.Utc))
            .Error.Code.Should().Be(SocialErrors.SlotNotReschedulable.Code);

        var cancelled = CreateDraftPost().Value;
        cancelled.Cancel().IsSuccess.Should().BeTrue();
        RescheduleUtc(cancelled, new DateTime(2026, 7, 1, 18, 0, 0, DateTimeKind.Utc))
            .Error.Code.Should().Be(SocialErrors.SlotNotReschedulable.Code);
    }

    /// <summary>
    /// Valida registro de revisão ao reagendar.
    /// </summary>
    [Fact]
    public void Reschedule_ComUtcValido_DeveRegistrarScheduleRevision()
    {
        var post = CreateDraftPost().Value;
        var previous = post.ScheduledAtUtc;
        var actorId = Guid.NewGuid();
        var revisedAt = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var newUtc = new DateTime(2026, 6, 10, 15, 0, 0, DateTimeKind.Utc);

        post.Reschedule(newUtc, actorId, revisedAt).IsSuccess.Should().BeTrue();

        post.ScheduledAtUtc.Should().Be(newUtc);
        post.ScheduleRevisions.Should().ContainSingle();
        var revision = post.ScheduleRevisions[0];
        revision.PreviousScheduledAtUtc.Should().Be(previous);
        revision.NewScheduledAtUtc.Should().Be(newUtc);
        revision.RevisedByUserId.Should().Be(actorId);
        revision.RevisedAtUtc.Should().Be(revisedAt);
    }

    /// <summary>
    /// Valida post Scheduled não aceita horário no passado.
    /// </summary>
    [Fact]
    public void Reschedule_EmScheduledComHorarioNoPassado_DeveRetornarScheduleInThePast()
    {
        var post = CreateDraftPost().Value;
        post.SubmitForApproval().IsSuccess.Should().BeTrue();
        post.Approve().IsSuccess.Should().BeTrue();
        post.Schedule().IsSuccess.Should().BeTrue();

        var revisedAt = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);
        var pastSlot = new DateTime(2026, 6, 10, 12, 0, 0, DateTimeKind.Utc);

        var result = post.Reschedule(pastSlot, Guid.NewGuid(), revisedAt);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.ScheduleInThePast.Code);
        post.ScheduleRevisions.Should().BeEmpty();
    }

    /// <summary>
    /// Valida Draft pode receber horário no passado.
    /// </summary>
    [Fact]
    public void Reschedule_EmDraftComHorarioNoPassado_DeveTerSucesso()
    {
        var post = CreateDraftPost().Value;
        var past = new DateTime(2020, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var revisedAt = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        post.Reschedule(past, Guid.NewGuid(), revisedAt).IsSuccess.Should().BeTrue();
        post.ScheduledAtUtc.Should().Be(past);
    }

    /// <summary>
    /// Em ChangesRequested, revisão de legenda atualiza o texto sem alterar status nem comentário do cliente.
    /// </summary>
    [Fact]
    public void ReviseCaption_EmChangesRequested_DeveAtualizarLegendaSemMudarStatus()
    {
        var post = CreateDraftPost().Value;
        post.SubmitForApproval().IsSuccess.Should().BeTrue();
        post.RequestChanges("Ajustar CTA").IsSuccess.Should().BeTrue();
        post.Status.Should().Be(OrganicPostStatus.ChangesRequested);
        var comment = post.ClientApprovalComment;

        var result = post.ReviseCaption("Nova legenda revisada");

        result.IsSuccess.Should().BeTrue();
        post.Caption.Should().Be("Nova legenda revisada");
        post.Status.Should().Be(OrganicPostStatus.ChangesRequested);
        post.ClientApprovalComment.Should().Be(comment);
    }

    /// <summary>
    /// Revisão de legenda fora de Draft ou ChangesRequested retorna InvalidTransition.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostStatus.Approved)]
    [InlineData(OrganicPostStatus.Scheduled)]
    [InlineData(OrganicPostStatus.Published)]
    public void ReviseCaption_ForaDeDraftOuChangesRequested_DeveRetornarInvalidTransition(OrganicPostStatus status)
    {
        var post = CreateDraftPost().Value;
        switch (status)
        {
            case OrganicPostStatus.Approved:
                post.SubmitForApproval().IsSuccess.Should().BeTrue();
                post.Approve().IsSuccess.Should().BeTrue();
                break;
            case OrganicPostStatus.Scheduled:
                post.SubmitForApproval().IsSuccess.Should().BeTrue();
                post.Approve().IsSuccess.Should().BeTrue();
                post.Schedule().IsSuccess.Should().BeTrue();
                break;
            case OrganicPostStatus.Published:
                post.SubmitForApproval().IsSuccess.Should().BeTrue();
                post.Approve().IsSuccess.Should().BeTrue();
                post.Schedule().IsSuccess.Should().BeTrue();
                post.MarkPublishing().IsSuccess.Should().BeTrue();
                post.MarkPublished("17841400000000000").IsSuccess.Should().BeTrue();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(status), status, null);
        }

        post.ReviseCaption("Texto").Error.Code.Should().Be(SocialErrors.InvalidTransition.Code);
    }

    /// <summary>
    /// Legenda vazia na revisão retorna CaptionRequired.
    /// </summary>
    [Fact]
    public void ReviseCaption_ComTextoVazio_DeveRetornarCaptionRequired()
    {
        var post = CreateDraftPost().Value;

        post.ReviseCaption("   ").Error.Code.Should().Be(SocialErrors.CaptionRequired.Code);
    }

    /// <summary>
    /// Reenvio a partir de ChangesRequested volta para PendingApproval mantendo comentário do cliente.
    /// </summary>
    [Fact]
    public void SubmitForApproval_EmChangesRequested_DeveVoltarParaPendingApproval()
    {
        var post = CreateDraftPost().Value;
        post.SubmitForApproval().IsSuccess.Should().BeTrue();
        post.RequestChanges("Trocar headline").IsSuccess.Should().BeTrue();
        post.ReviseCaption("Legenda ajustada").IsSuccess.Should().BeTrue();

        post.SubmitForApproval().IsSuccess.Should().BeTrue();

        post.Status.Should().Be(OrganicPostStatus.PendingApproval);
        post.ClientApprovalComment.Should().Be("Trocar headline");
    }

    /// <summary>
    /// ChangesRequested permite reagendamento como Draft.
    /// </summary>
    [Fact]
    public void Reschedule_EmChangesRequested_DeveRegistrarRevisao()
    {
        var post = CreateDraftPost().Value;
        post.SubmitForApproval().IsSuccess.Should().BeTrue();
        post.RequestChanges("Mover para outro dia").IsSuccess.Should().BeTrue();
        var newUtc = new DateTime(2026, 6, 20, 15, 0, 0, DateTimeKind.Utc);

        post.Reschedule(newUtc, Guid.NewGuid(), new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc))
            .IsSuccess.Should().BeTrue();
        post.ScheduledAtUtc.Should().Be(newUtc);
        post.ScheduleRevisions.Should().ContainSingle();
    }

    /// <summary>
    /// Valida instantes não UTC são rejeitados.
    /// </summary>
    [Fact]
    public void Reschedule_ComKindDiferenteDeUtc_DeveRetornarScheduleInstantNotUtc()
    {
        var post = CreateDraftPost().Value;
        var local = new DateTime(2026, 7, 1, 15, 0, 0, DateTimeKind.Local);

        post.Reschedule(local, Guid.NewGuid(), new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc))
            .Error.Code.Should().Be(SocialErrors.ScheduleInstantNotUtc.Code);
    }

    private static Result RescheduleUtc(OrganicPost post, DateTime newUtc) =>
        post.Reschedule(newUtc, Guid.NewGuid(), new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc));

    /// <summary>
    /// Valida conversão de horário local para UTC no fuso America/Sao_Paulo.
    /// </summary>
    [Fact]
    public void Create_DevePersistirScheduledAtUtc()
    {
        var local = new DateTime(2026, 1, 15, 10, 0, 0);
        var post = OrganicPost.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.SocialProof,
            "Post",
            local,
            SaoPauloTimeZone).Value;

        var tz = TimeZoneInfo.FindSystemTimeZoneById(SaoPauloTimeZone);
        var expectedUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), tz);

        post.ScheduledAtUtc.Should().Be(expectedUtc);
    }

    /// <summary>
    /// Reel aprovado substitui a mídia por um MP4 9:16 dentro do teto de 15 segundos.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostFormat.Reel, OrganicPlatform.Instagram)]
    [InlineData(OrganicPostFormat.TikTokVideo, OrganicPlatform.TikTok)]
    [InlineData(OrganicPostFormat.StoryVideo, OrganicPlatform.Instagram)]
    public void ReplaceGeneratedVideo_EmApprovedFormatoDeVideo_DeveAnexarMp4(
        OrganicPostFormat format,
        OrganicPlatform platform)
    {
        var post = SeedApprovedVideo(format, platform);

        var replace = post.ReplaceGeneratedVideo(
            "organic-media/durable/key.mp4",
            OrganicMediaMimeTypes.Mp4,
            1080,
            1920,
            durationMilliseconds: 15_000);

        replace.IsSuccess.Should().BeTrue();
        post.Media.Should().ContainSingle();
        post.Media[0].ObjectKey.Should().Be("organic-media/durable/key.mp4");
        post.Media[0].AspectLabel.Should().Be(AspectRatioRules.Label916);
        post.Media[0].DurationMilliseconds.Should().Be(15_000);
        post.Media[0].MimeType.Should().Be(OrganicMediaMimeTypes.Mp4);
    }

    /// <summary>
    /// Substituição de vídeo fora de Approved retorna InvalidTransition.
    /// </summary>
    [Fact]
    public void ReplaceGeneratedVideo_ForaDeApproved_DeveRetornarInvalidTransition()
    {
        var post = OrganicPost.CreateEditorialDraft(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.Reel,
            ContentPillar.Authority,
            "Reel",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone).Value;

        post.ReplaceGeneratedVideo("key.mp4", OrganicMediaMimeTypes.Mp4, 1080, 1920, 15_000)
            .Error.Code.Should().Be(SocialErrors.InvalidTransition.Code);
    }

    /// <summary>
    /// Formato de imagem recusa vídeo gerado.
    /// </summary>
    [Fact]
    public void ReplaceGeneratedVideo_EmFeedImage_DeveRetornarVideoGenerationFormatUnsupported()
    {
        var post = CreateDraftPost().Value;
        post.SubmitForApproval().IsSuccess.Should().BeTrue();
        post.Approve().IsSuccess.Should().BeTrue();

        post.ReplaceGeneratedVideo("key.mp4", OrganicMediaMimeTypes.Mp4, 1080, 1920, 15_000)
            .Error.Code.Should().Be(SocialErrors.VideoGenerationFormatUnsupported.Code);
    }

    /// <summary>
    /// Proporção diferente de 9:16 devolve MediaAspectInvalid.
    /// </summary>
    [Fact]
    public void ReplaceGeneratedVideo_ProporcaoInvalida_DeveRetornarMediaAspectInvalid()
    {
        var post = SeedApprovedVideo(OrganicPostFormat.Reel, OrganicPlatform.Instagram);

        post.ReplaceGeneratedVideo("key.mp4", OrganicMediaMimeTypes.Mp4, 1080, 1080, 15_000)
            .Error.Code.Should().Be(SocialErrors.MediaAspectInvalid.Code);
        post.Media.Should().BeEmpty();
    }

    /// <summary>
    /// Duração acima de 15 segundos devolve VideoDurationInvalid.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(15_001)]
    [InlineData(60_000)]
    public void ReplaceGeneratedVideo_DuracaoForaDoTeto_DeveRetornarVideoDurationInvalid(int durationMilliseconds)
    {
        var post = SeedApprovedVideo(OrganicPostFormat.Reel, OrganicPlatform.Instagram);

        post.ReplaceGeneratedVideo("key.mp4", OrganicMediaMimeTypes.Mp4, 1080, 1920, durationMilliseconds)
            .Error.Code.Should().Be(SocialErrors.VideoDurationInvalid.Code);
        post.Media.Should().BeEmpty();
    }

    /// <summary>
    /// Imagem no lugar de MP4 é recusada.
    /// </summary>
    [Fact]
    public void ReplaceGeneratedVideo_ComMimeDeImagem_DeveRecusar()
    {
        var post = SeedApprovedVideo(OrganicPostFormat.Reel, OrganicPlatform.Instagram);

        post.ReplaceGeneratedVideo("key.png", OrganicMediaMimeTypes.Png, 1080, 1920, 15_000)
            .IsFailure.Should().BeTrue();
        post.Media.Should().BeEmpty();
    }

    private static OrganicPost SeedApprovedVideo(OrganicPostFormat format, OrganicPlatform platform)
    {
        var post = OrganicPost.CreateEditorialDraft(
            Guid.NewGuid(),
            Guid.NewGuid(),
            platform,
            format,
            ContentPillar.Authority,
            "Vídeo",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone).Value;
        post.SubmitForApproval().IsSuccess.Should().BeTrue();
        post.Approve().IsSuccess.Should().BeTrue();
        return post;
    }

    private static Result<OrganicPost> CreateDraftPost()
    {
        return OrganicPost.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Legenda válida",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone);
    }

    private static OrganicPost SeedApprovedCarousel()
    {
        var post = OrganicPost.CreateEditorialDraft(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedCarousel,
            ContentPillar.Authority,
            "Carrossel",
            new DateTime(2026, 6, 2, 10, 0, 0),
            SaoPauloTimeZone).Value;
        post.SubmitForApproval().IsSuccess.Should().BeTrue();
        post.Approve().IsSuccess.Should().BeTrue();
        return post;
    }
}
