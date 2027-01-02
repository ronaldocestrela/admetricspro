using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using SocialPublishing.Application.Posts.DTOs;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;
using UnitTests.Frontend.Common;
using WebApp.Components.Social;
using Microsoft.Extensions.Caching.Memory;
using WebApp.Services.Social;
using Xunit;

namespace UnitTests.Frontend.Social;

/// <summary>
/// Testes bUnit do diálogo <see cref="OrganicPostDetailDialog"/>.
/// </summary>
public sealed class OrganicPostDetailDialogTests : BunitTestBase
{
    private readonly ISocialPublishingClient _socialClient = Substitute.For<ISocialPublishingClient>();

    /// <summary>
    /// Registra mock do cliente social.
    /// </summary>
    public OrganicPostDetailDialogTests()
    {
        Services.AddMemoryCache();
        Services.AddSingleton<ISocialMediaPreviewCache, SocialMediaPreviewCache>();
        Services.AddSingleton(_socialClient);
    }

    /// <summary>
    /// Post aprovado em feed deve exibir botão de gerar imagem.
    /// </summary>
    [Fact]
    public void ApprovedFeedImage_ShouldRenderGenerateImageButton()
    {
        var workspaceId = Guid.NewGuid();
        var post = SamplePost(workspaceId, OrganicPostStatus.Approved);

        var cut = Render<OrganicPostDetailDialog>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.Post, post));

        cut.Find("[data-testid='organic-post-detail-generate-image']").Should().NotBeNull();
    }

    /// <summary>
    /// Post em rascunho não deve exibir botão de gerar imagem.
    /// </summary>
    [Fact]
    public void Draft_ShouldNotRenderGenerateImageButton()
    {
        var workspaceId = Guid.NewGuid();
        var post = SamplePost(workspaceId, OrganicPostStatus.Draft);

        var cut = Render<OrganicPostDetailDialog>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.Post, post));

        cut.FindAll("[data-testid='organic-post-detail-generate-image']").Should().BeEmpty();
        cut.FindAll("[data-testid='organic-post-detail-generate-video']").Should().BeEmpty();
    }

    /// <summary>
    /// Post aprovado em carrossel ou Story estático deve exibir gerar imagem.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostFormat.FeedCarousel)]
    [InlineData(OrganicPostFormat.StoryImage)]
    public void ApprovedImageFormat_ShouldRenderGenerateImageButton(OrganicPostFormat format)
    {
        var workspaceId = Guid.NewGuid();
        var post = SamplePost(workspaceId, OrganicPostStatus.Approved) with { Format = format };

        var cut = Render<OrganicPostDetailDialog>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.Post, post));

        cut.Find("[data-testid='organic-post-detail-generate-image']").Should().NotBeNull();
        cut.FindAll("[data-testid='organic-post-detail-generate-video']").Should().BeEmpty();
    }

    /// <summary>
    /// Post aprovado em Reel, TikTok ou Story em vídeo deve exibir gerar vídeo.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostFormat.Reel)]
    [InlineData(OrganicPostFormat.TikTokVideo)]
    [InlineData(OrganicPostFormat.StoryVideo)]
    public void ApprovedVideoFormat_ShouldRenderGenerateVideoButton(OrganicPostFormat format)
    {
        var workspaceId = Guid.NewGuid();
        var post = SamplePost(workspaceId, OrganicPostStatus.Approved) with
        {
            Format = format,
            Platform = format == OrganicPostFormat.TikTokVideo ? OrganicPlatform.TikTok : OrganicPlatform.Instagram,
        };

        var cut = Render<OrganicPostDetailDialog>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.Post, post));

        cut.Find("[data-testid='organic-post-detail-generate-video']").Should().NotBeNull();
        cut.FindAll("[data-testid='organic-post-detail-generate-image']").Should().BeEmpty();
    }

    /// <summary>
    /// Clique em gerar imagem mostra Running até o job terminar.
    /// </summary>
    [Fact]
    public async Task GenerateImage_ShouldShowRunningUntilJobCompletes()
    {
        var workspaceId = Guid.NewGuid();
        var post = SamplePost(workspaceId, OrganicPostStatus.Approved);
        var pending = new TaskCompletionSource<Result<OrganicPostDto>>();
        _socialClient.GeneratePostImageAsync(workspaceId, post.Id, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(pending.Task);

        var cut = Render<OrganicPostDetailDialog>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.Post, post));

        var click = cut.Find("[data-testid='organic-post-detail-generate-image']")
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='organic-post-detail-generation-running']").TextContent.Should().Contain("Running");
        });

        pending.SetResult(Result<OrganicPostDto>.Success(post with
        {
            Media = [new OrganicPostMediaItemDto(Guid.NewGuid(), "image/png", 1080, 1350, "4:5", "https://cdn.test/a.png")],
        }));
        await click;
        cut.FindAll("[data-testid='organic-post-detail-generation-running']").Should().BeEmpty();
    }

    /// <summary>
    /// Falha de geração exibe o código estável.
    /// </summary>
    [Fact]
    public async Task GenerateImage_WhenFailed_ShouldShowStableErrorCode()
    {
        var workspaceId = Guid.NewGuid();
        var post = SamplePost(workspaceId, OrganicPostStatus.Approved);
        _socialClient.GeneratePostImageAsync(workspaceId, post.Id, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<OrganicPostDto>.Failure(SocialPublishing.Domain.SocialErrors.ImageGenerationFailed)));

        var cut = Render<OrganicPostDetailDialog>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.Post, post));

        await cut.Find("[data-testid='organic-post-detail-generate-image']")
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.Find("[data-testid='organic-post-detail-error']").TextContent
            .Should().Contain("Social.ImageGenerationFailed");
    }

    /// <summary>
    /// Clique em gerar vídeo acompanha a corrida e mostra o código estável em falha.
    /// </summary>
    [Fact]
    public async Task GenerateVideo_WhenFailed_ShouldShowStableErrorCode()
    {
        var workspaceId = Guid.NewGuid();
        var post = SamplePost(workspaceId, OrganicPostStatus.Approved) with { Format = OrganicPostFormat.Reel };
        _socialClient.GeneratePostVideoAsync(workspaceId, post.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<OrganicPostDto>.Failure(SocialPublishing.Domain.SocialErrors.VideoGenerationFailed)));

        var cut = Render<OrganicPostDetailDialog>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.Post, post));

        await cut.Find("[data-testid='organic-post-detail-generate-video']")
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await _socialClient.Received(1).GeneratePostVideoAsync(workspaceId, post.Id, Arg.Any<CancellationToken>());
        cut.Find("[data-testid='organic-post-detail-error']").TextContent
            .Should().Contain("Social.VideoGenerationFailed");
    }

    /// <summary>
    /// Carrossel com mídia lista os slides na prévia.
    /// </summary>
    [Fact]
    public void CarouselWithMedia_ShouldListSlidePreviews()
    {
        var workspaceId = Guid.NewGuid();
        var post = SamplePost(workspaceId, OrganicPostStatus.Approved) with
        {
            Format = OrganicPostFormat.FeedCarousel,
            Media =
            [
                new OrganicPostMediaItemDto(Guid.NewGuid(), "image/png", 1080, 1350, "4:5", "https://cdn.test/slide-1.png"),
                new OrganicPostMediaItemDto(Guid.NewGuid(), "image/png", 1080, 1350, "4:5", "https://cdn.test/slide-2.png"),
            ],
        };

        var cut = Render<OrganicPostDetailDialog>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.Post, post));

        cut.FindAll("[data-testid='organic-post-detail-carousel-slide']").Count.Should().Be(2);
        cut.FindAll("[data-testid='organic-post-detail-carousel-slide']")[1]
            .GetAttribute("src").Should().Be("https://cdn.test/slide-2.png");
    }

    /// <summary>
    /// Vídeo com URL pública usa a mesma prévia da API.
    /// </summary>
    [Fact]
    public void VideoWithPublicUrl_ShouldRenderVideoPreview()
    {
        var workspaceId = Guid.NewGuid();
        var post = SamplePost(workspaceId, OrganicPostStatus.Approved) with
        {
            Format = OrganicPostFormat.Reel,
            Media =
            [
                new OrganicPostMediaItemDto(Guid.NewGuid(), "video/mp4", 1080, 1920, "9:16", "https://api.test/api/v1/public/media/video.opaco"),
            ],
        };

        var cut = Render<OrganicPostDetailDialog>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.Post, post));

        cut.Find("[data-testid='organic-post-detail-video-preview']")
            .GetAttribute("src").Should().Be("https://api.test/api/v1/public/media/video.opaco");
    }

    /// <summary>
    /// Story aprovado com mídia mantém Agendar publicação e exibe Social.PublishFormatUnsupported.
    /// </summary>
    [Fact]
    public async Task StoryApprovedWithMedia_Schedule_ShouldShowPublishFormatUnsupported()
    {
        var workspaceId = Guid.NewGuid();
        var post = SamplePost(workspaceId, OrganicPostStatus.Approved) with
        {
            Format = OrganicPostFormat.StoryImage,
            Media =
            [
                new OrganicPostMediaItemDto(Guid.NewGuid(), "image/png", 1080, 1920, "9:16", "https://cdn.test/story.png"),
            ],
        };
        _socialClient.SchedulePostAsync(workspaceId, post.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<OrganicPostDto>.Failure(SocialPublishing.Domain.SocialErrors.PublishFormatUnsupported)));

        var cut = Render<OrganicPostDetailDialog>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.Post, post));

        cut.Find("[data-testid='organic-post-detail-schedule']").Should().NotBeNull();
        await cut.Find("[data-testid='organic-post-detail-schedule']")
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.Find("[data-testid='organic-post-detail-error']").TextContent
            .Should().Contain("Social.PublishFormatUnsupported");
        cut.Find("[data-testid='organic-post-detail-schedule']").Should().NotBeNull();
    }

    /// <summary>
    /// Com URL pública da API, não deve chamar o cliente autenticado de mídia.
    /// </summary>
    [Fact]
    public void WithPublicApiUrl_ShouldNotCallSocialClientForPreview()
    {
        var workspaceId = Guid.NewGuid();
        var post = SamplePost(workspaceId, OrganicPostStatus.Approved) with
        {
            Media =
            [
                new OrganicPostMediaItemDto(
                    Guid.NewGuid(),
                    "image/png",
                    1080,
                    1350,
                    "4:5",
                    "https://api.test/api/v1/public/media/token.opaco"),
            ],
        };

        var cut = Render<OrganicPostDetailDialog>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.Post, post));

        var img = cut.Find("[data-testid='organic-post-detail-image-preview']");
        img.GetAttribute("src").Should().Be("https://api.test/api/v1/public/media/token.opaco");
        _socialClient.DidNotReceive().GetPostMediaContentAsync(
            Arg.Any<Guid>(),
            Arg.Any<Guid>(),
            Arg.Any<Guid>(),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Preview deve usar a URL pública retornada pela API.
    /// </summary>
    [Fact]
    public void WithMedia_ShouldRenderPreviewUrl()
    {
        var workspaceId = Guid.NewGuid();
        var post = SamplePost(workspaceId, OrganicPostStatus.Approved) with
        {
            Media =
            [
                new OrganicPostMediaItemDto(
                    Guid.NewGuid(),
                    "image/png",
                    1080,
                    1350,
                    "4:5",
                    "https://cdn.test/preview.png"),
            ],
        };

        var cut = Render<OrganicPostDetailDialog>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.Post, post));

        cut.Find("[data-testid='organic-post-detail-image-frame']").Should().NotBeNull();
        var img = cut.Find("[data-testid='organic-post-detail-image-preview']");
        img.GetAttribute("src").Should().Be("https://cdn.test/preview.png");
    }

    /// <summary>
    /// Sem URL pública, a prévia usa o conteúdo autenticado da API.
    /// </summary>
    [Fact]
    public void WithoutPublicUrl_ShouldRenderTicketPreviewUrlFromApi()
    {
        var workspaceId = Guid.NewGuid();
        var assetId = Guid.NewGuid();
        var post = SamplePost(workspaceId, OrganicPostStatus.Approved) with
        {
            Media =
            [
                new OrganicPostMediaItemDto(assetId, "image/png", 1080, 1350, "4:5", null),
            ],
        };

        const string previewBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";
        _socialClient.GetPostMediaContentAsync(workspaceId, post.Id, assetId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<OrganicPostMediaContentDto>.Success(
                new OrganicPostMediaContentDto("image/png", previewBase64))));

        var cut = Render<OrganicPostDetailDialog>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.Post, post));

        cut.WaitForAssertion(() =>
        {
            var img = cut.Find("[data-testid='organic-post-detail-image-preview']");
            img.GetAttribute("src").Should().StartWith("/social/media-preview/");
        });
    }

    /// <summary>
    /// Com mídia e prévia visível, o botão de baixar imagem deve aparecer.
    /// </summary>
    [Fact]
    public void WithMedia_ShouldRenderDownloadImageButton()
    {
        var workspaceId = Guid.NewGuid();
        var post = SamplePost(workspaceId, OrganicPostStatus.Approved) with
        {
            Media =
            [
                new OrganicPostMediaItemDto(
                    Guid.NewGuid(),
                    "image/png",
                    1080,
                    1350,
                    "4:5",
                    "https://cdn.test/preview.png"),
            ],
        };

        var cut = Render<OrganicPostDetailDialog>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.Post, post));

        cut.Find("[data-testid='organic-post-detail-download-image']").Should().NotBeNull();
    }

    /// <summary>
    /// Sem mídia, o botão de baixar imagem não deve aparecer.
    /// </summary>
    [Fact]
    public void WithoutMedia_ShouldNotRenderDownloadImageButton()
    {
        var workspaceId = Guid.NewGuid();
        var post = SamplePost(workspaceId, OrganicPostStatus.Approved);

        var cut = Render<OrganicPostDetailDialog>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.Post, post));

        cut.FindAll("[data-testid='organic-post-detail-download-image']").Should().BeEmpty();
    }

    /// <summary>
    /// O clique em baixar deve buscar o conteúdo autenticado e invocar o helper JS.
    /// </summary>
    [Fact]
    public async Task WhenDownloadImageClicked_InvokesJsDownloadBase64()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var workspaceId = Guid.NewGuid();
        var assetId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = SamplePost(workspaceId, OrganicPostStatus.Approved) with
        {
            Id = postId,
            Media =
            [
                new OrganicPostMediaItemDto(
                    assetId,
                    "image/png",
                    1080,
                    1350,
                    "4:5",
                    "https://cdn.test/preview.png"),
            ],
        };

        const string previewBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";
        _socialClient.GetPostMediaContentAsync(workspaceId, postId, assetId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<OrganicPostMediaContentDto>.Success(
                new OrganicPostMediaContentDto("image/png", previewBase64))));

        var cut = Render<OrganicPostDetailDialog>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.Post, post));

        var downloadBtn = cut.Find("[data-testid='organic-post-detail-download-image']");
        await cut.InvokeAsync(() => downloadBtn.Click());

        await _socialClient.Received(1).GetPostMediaContentAsync(
            workspaceId,
            postId,
            assetId,
            Arg.Any<CancellationToken>());

        var invocation = JSInterop.VerifyInvoke("fileDownload.downloadBase64");
        invocation.Arguments.Should().HaveCount(3);
        invocation.Arguments[0]?.ToString().Should().Be($"post-{postId}.png");
        invocation.Arguments[1]?.ToString().Should().Be("image/png");
        invocation.Arguments[2]?.ToString().Should().Be(previewBase64);
    }

    private static OrganicPostDto SamplePost(Guid workspaceId, OrganicPostStatus status) =>
        new(
            Guid.NewGuid(),
            workspaceId,
            Guid.Empty,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Legenda",
            new DateTime(2026, 11, 10, 13, 0, 0, DateTimeKind.Utc),
            status);
}