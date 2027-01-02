using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Options;
using SocialPublishing.Application.Planning.Images;
using SocialPublishing.Application.Posts.Commands.ExecutePostImageGeneration;
using SocialPublishing.Application.Posts.Commands.GeneratePostImage;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;
using SocialPublishing.Infrastructure.Media;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Application;

/// <summary>
/// Testes de geração de carrossel e Story estático (roadmap 02, fase 4).
/// </summary>
public sealed class GenerateCarouselImageCommandTests
{
    private static readonly byte[] MinimalPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    /// <summary>
    /// Carrossel aprovado gera N slides e substitui a coleção só no fim.
    /// </summary>
    [Fact]
    public async Task Handle_CarrosselAprovado_DeveAnexarTodosOsSlides()
    {
        var setup = CreateCarouselSetup();
        var generator = Substitute.For<ISocialImageGenerator>();
        generator.GenerateAsync(Arg.Any<ImageBrief>(), Arg.Any<CancellationToken>())
            .Returns(Result<GeneratedSocialImage>.Success(new GeneratedSocialImage(MinimalPng, OrganicMediaMimeTypes.Png)));

        var result = await setup.Handler(generator).Handle(
            new GeneratePostImageCommand(setup.Host.WorkspaceId, setup.Post.Id),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        setup.Post.Media.Should().HaveCount(2);
        await generator.Received(2).GenerateAsync(Arg.Any<ImageBrief>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// A corrida ImageGeneration gera o carrossel sem RBAC de usuário.
    /// </summary>
    [Fact]
    public async Task Handle_CorridaSemUsuarioAutenticado_DeveGerarCarrossel()
    {
        var setup = CreateCarouselSetup();
        setup.Host.CurrentUserContext.IsAuthenticated.Returns(false);
        setup.Host.CurrentUserContext.UserId.Returns((Guid?)null);
        var generator = Substitute.For<ISocialImageGenerator>();
        generator.GenerateAsync(Arg.Any<ImageBrief>(), Arg.Any<CancellationToken>())
            .Returns(Result<GeneratedSocialImage>.Success(new GeneratedSocialImage(MinimalPng, OrganicMediaMimeTypes.Png)));

        var result = await setup.ExecuteHandler(generator).Handle(
            new ExecutePostImageGenerationCommand(setup.Host.WorkspaceId, setup.Post.Id),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        setup.Post.Media.Should().HaveCount(2);
    }

    /// <summary>
    /// Falha no segundo slide não troca a coleção e preserva o checkpoint do primeiro.
    /// </summary>
    [Fact]
    public async Task Handle_FalhaNoSegundoSlide_NaoDeveSubstituirColecao()
    {
        var setup = CreateCarouselSetup();
        var generator = Substitute.For<ISocialImageGenerator>();
        generator.GenerateAsync(Arg.Any<ImageBrief>(), Arg.Any<CancellationToken>())
            .Returns(
                Result<GeneratedSocialImage>.Success(new GeneratedSocialImage(MinimalPng, OrganicMediaMimeTypes.Png)),
                Result<GeneratedSocialImage>.Failure(SocialErrors.ImageGenerationFailed));

        var result = await setup.Handler(generator).Handle(
            new GeneratePostImageCommand(setup.Host.WorkspaceId, setup.Post.Id),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        setup.Post.Media.Should().BeEmpty();
        var checkpoints = await setup.Checkpoints.ListByPostIdAsync(setup.Post.Id, CancellationToken.None);
        checkpoints.Should().ContainSingle(item => item.SlideIndex == 0);
        setup.Store.SavedCount.Should().Be(1);
    }

    /// <summary>
    /// Retry reusa o slide já checkpointado e só gera o que falta.
    /// </summary>
    [Fact]
    public async Task Handle_RetryAposFalhaParcial_NaoDeveRegenerarSlidePronto()
    {
        var setup = CreateCarouselSetup();
        var failing = Substitute.For<ISocialImageGenerator>();
        failing.GenerateAsync(Arg.Any<ImageBrief>(), Arg.Any<CancellationToken>())
            .Returns(
                Result<GeneratedSocialImage>.Success(new GeneratedSocialImage(MinimalPng, OrganicMediaMimeTypes.Png)),
                Result<GeneratedSocialImage>.Failure(SocialErrors.ImageGenerationFailed));
        await setup.Handler(failing).Handle(
            new GeneratePostImageCommand(setup.Host.WorkspaceId, setup.Post.Id),
            CancellationToken.None);

        var retry = Substitute.For<ISocialImageGenerator>();
        retry.GenerateAsync(Arg.Any<ImageBrief>(), Arg.Any<CancellationToken>())
            .Returns(Result<GeneratedSocialImage>.Success(new GeneratedSocialImage(MinimalPng, OrganicMediaMimeTypes.Png)));

        var result = await setup.Handler(retry).Handle(
            new GeneratePostImageCommand(setup.Host.WorkspaceId, setup.Post.Id),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        setup.Post.Media.Should().HaveCount(2);
        await retry.Received(1).GenerateAsync(Arg.Any<ImageBrief>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Story estático gera um PNG 9:16.
    /// </summary>
    [Fact]
    public async Task Handle_StoryImageAprovado_DeveAnexarMidia916()
    {
        var host = new OrganicPostLifecycleCommandTestHost();
        var idea = ContentIdea.Create(
            new DateOnly(2026, 11, 2),
            OrganicPlatform.Instagram,
            OrganicPostFormat.StoryImage,
            ContentPillar.Authority,
            "Gancho",
            "Ângulo",
            "CTA",
            Guid.NewGuid(),
            "plan.d30.0",
            "Texto no terço superior",
            scenes: null,
            slides: null,
            forbiddenTerms: []).Value;
        var post = OrganicPost.CreateEditorialDraft(
            host.WorkspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.StoryImage,
            ContentPillar.Authority,
            "Story",
            new DateTime(2026, 11, 2, 10, 0, 0),
            "America/Sao_Paulo",
            idea.Id).Value;
        post.AcceptMaterializedIdea().IsSuccess.Should().BeTrue();
        host.PostRepository.AllPosts.Add(post);

        var pack = SeedApprovedPack(host.WorkspaceId, idea);
        var packs = Substitute.For<IContentIdeaPackRepository>();
        packs.GetByIdeaIdAsync(idea.Id, Arg.Any<CancellationToken>()).Returns(pack);

        var generator = Substitute.For<ISocialImageGenerator>();
        generator.GenerateAsync(Arg.Any<ImageBrief>(), Arg.Any<CancellationToken>())
            .Returns(Result<GeneratedSocialImage>.Success(new GeneratedSocialImage(MinimalPng, OrganicMediaMimeTypes.Png)));

        var handler = CreateHandler(host, generator, packs, new InMemoryCheckpointRepository(), new TrackingStore());
        var result = await handler.Handle(
            new GeneratePostImageCommand(host.WorkspaceId, post.Id),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        post.Media.Should().ContainSingle();
        post.Media[0].Width.Should().Be(1080);
        post.Media[0].Height.Should().Be(1920);
        await generator.Received(1).GenerateAsync(
            Arg.Is<ImageBrief>(brief => brief.AspectRatio == ImageBriefBuilder.StoryAspectRatio),
            Arg.Any<CancellationToken>());
    }

    private static CarouselSetup CreateCarouselSetup()
    {
        var host = new OrganicPostLifecycleCommandTestHost();
        var idea = ContentIdea.Create(
            new DateOnly(2026, 11, 2),
            OrganicPlatform.Instagram,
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
                new ContentIdeaSlide("Capa", "Produto claro"),
                new ContentIdeaSlide("Prova", "Depoimento"),
            ],
            forbiddenTerms: []).Value;
        var post = OrganicPost.CreateEditorialDraft(
            host.WorkspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedCarousel,
            ContentPillar.Authority,
            "Carrossel",
            new DateTime(2026, 11, 2, 10, 0, 0),
            "America/Sao_Paulo",
            idea.Id).Value;
        post.AcceptMaterializedIdea().IsSuccess.Should().BeTrue();
        host.PostRepository.AllPosts.Add(post);

        var pack = SeedApprovedPack(host.WorkspaceId, idea);
        var packs = Substitute.For<IContentIdeaPackRepository>();
        packs.GetByIdeaIdAsync(idea.Id, Arg.Any<CancellationToken>()).Returns(pack);
        var checkpoints = new InMemoryCheckpointRepository();
        var store = new TrackingStore();
        return new CarouselSetup(
            host,
            post,
            checkpoints,
            store,
            generator => CreateHandler(host, generator, packs, checkpoints, store),
            generator => CreateExecuteHandler(host, generator, packs, checkpoints, store));
    }

    private static ContentIdeaPack SeedApprovedPack(Guid workspaceId, ContentIdea idea)
    {
        var pack = ContentIdeaPack.CreateProposed(
            workspaceId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            idea.StrategyProposalId,
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            "America/Sao_Paulo",
            5,
            [idea]).Value;
        pack.SubmitForApproval().IsSuccess.Should().BeTrue();
        pack.Approve().IsSuccess.Should().BeTrue();
        return pack;
    }

    private static GeneratePostImageCommandHandler CreateHandler(
        OrganicPostLifecycleCommandTestHost host,
        ISocialImageGenerator generator,
        IContentIdeaPackRepository packs,
        IGeneratedCarouselSlideCheckpointRepository checkpoints,
        IOrganicMediaStore store)
    {
        var brandVoiceRepository = Substitute.For<IBrandVoiceRepository>();
        brandVoiceRepository.GetByWorkspaceAsync(host.WorkspaceId, Arg.Any<CancellationToken>())
            .Returns(BrandVoiceProfile.Create(
                host.WorkspaceId, "Tom", "Persona", [], [], EmojiPolicy.Sparingly, 20, 40, 20, 25, 15).Value);
        var mediaUrlResolver = Substitute.For<IOrganicMediaPublicUrlResolver>();
        mediaUrlResolver.ResolvePublicUrl(Arg.Any<string>(), Arg.Any<string>())
            .Returns(Result<string>.Failure(SocialErrors.MediaPublicBaseUrlMissing));

        return new GeneratePostImageCommandHandler(
            host.PostRepository,
            brandVoiceRepository,
            generator,
            new ImageSharpFeedImageNormalizer(),
            Substitute.For<IBrandLogoStore>(),
            store,
            mediaUrlResolver,
            host.UnitOfWork,
            host.TenantContextAccessor,
            host.CurrentUserContext,
            Options.Create(new SocialImageAiOptions { ImageSize = "1K" }),
            packs,
            checkpoints);
    }

    private static ExecutePostImageGenerationCommandHandler CreateExecuteHandler(
        OrganicPostLifecycleCommandTestHost host,
        ISocialImageGenerator generator,
        IContentIdeaPackRepository packs,
        IGeneratedCarouselSlideCheckpointRepository checkpoints,
        IOrganicMediaStore store)
    {
        var brandVoiceRepository = Substitute.For<IBrandVoiceRepository>();
        brandVoiceRepository.GetByWorkspaceAsync(host.WorkspaceId, Arg.Any<CancellationToken>())
            .Returns(BrandVoiceProfile.Create(
                host.WorkspaceId, "Tom", "Persona", [], [], EmojiPolicy.Sparingly, 20, 40, 20, 25, 15).Value);
        var mediaUrlResolver = Substitute.For<IOrganicMediaPublicUrlResolver>();
        mediaUrlResolver.ResolvePublicUrl(Arg.Any<string>(), Arg.Any<string>())
            .Returns(Result<string>.Failure(SocialErrors.MediaPublicBaseUrlMissing));

        return new ExecutePostImageGenerationCommandHandler(
            host.PostRepository,
            brandVoiceRepository,
            generator,
            new ImageSharpFeedImageNormalizer(),
            Substitute.For<IBrandLogoStore>(),
            store,
            mediaUrlResolver,
            host.UnitOfWork,
            host.TenantContextAccessor,
            host.CurrentUserContext,
            Options.Create(new SocialImageAiOptions { ImageSize = "1K" }),
            packs,
            checkpoints);
    }

    private sealed record CarouselSetup(
        OrganicPostLifecycleCommandTestHost Host,
        OrganicPost Post,
        InMemoryCheckpointRepository Checkpoints,
        TrackingStore Store,
        Func<ISocialImageGenerator, GeneratePostImageCommandHandler> Handler,
        Func<ISocialImageGenerator, ExecutePostImageGenerationCommandHandler> ExecuteHandler);

    private sealed class InMemoryCheckpointRepository : IGeneratedCarouselSlideCheckpointRepository
    {
        private readonly List<GeneratedCarouselSlideCheckpoint> _items = [];

        public Task<IReadOnlyList<GeneratedCarouselSlideCheckpoint>> ListByPostIdAsync(
            Guid postId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<GeneratedCarouselSlideCheckpoint>>(
                _items.Where(item => item.PostId == postId).OrderBy(item => item.SlideIndex).ToList());

        public Task UpsertAsync(GeneratedCarouselSlideCheckpoint checkpoint, CancellationToken cancellationToken = default)
        {
            _items.RemoveAll(item => item.PostId == checkpoint.PostId && item.SlideIndex == checkpoint.SlideIndex);
            _items.Add(checkpoint);
            return Task.CompletedTask;
        }

        public Task DeleteByPostIdAsync(Guid postId, CancellationToken cancellationToken = default)
        {
            _items.RemoveAll(item => item.PostId == postId);
            return Task.CompletedTask;
        }
    }

    private sealed class TrackingStore : IOrganicMediaStore
    {
        private readonly Dictionary<string, byte[]> _objects = new(StringComparer.Ordinal);

        public int SavedCount => _objects.Count;

        public Task<Result<string>> SaveAsync(
            Guid tenantId,
            Guid workspaceId,
            Guid assetId,
            Stream content,
            string contentType,
            OrganicMediaStorageTier tier,
            CancellationToken cancellationToken = default)
        {
            using var memory = new MemoryStream();
            content.CopyTo(memory);
            var key = $"organic-media/durable/{tenantId:N}/{workspaceId:N}/{assetId:N}";
            _objects[key] = memory.ToArray();
            return Task.FromResult(Result<string>.Success(key));
        }

        public Task<Result<Stream>> OpenReadAsync(string objectKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<Stream>.Success(new MemoryStream(_objects[objectKey])));

        public Task<Result> DeleteAsync(string objectKey, CancellationToken cancellationToken = default)
        {
            _objects.Remove(objectKey);
            return Task.FromResult(Result.Success());
        }
    }
}
