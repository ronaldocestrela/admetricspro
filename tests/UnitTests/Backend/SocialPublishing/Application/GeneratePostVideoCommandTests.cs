using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using NSubstitute;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Planning.Videos;
using SocialPublishing.Application.Posts.Commands.ExecutePostVideoGeneration;
using SocialPublishing.Application.Posts.Commands.GeneratePostVideo;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;
using Xunit;
using ContentPillar = SocialPublishing.Domain.Brand.ContentPillar;

namespace UnitTests.Backend.SocialPublishing.Application;

/// <summary>
/// Testes de geração de vídeo orgânico com sonda falsa.
/// </summary>
public sealed class GeneratePostVideoCommandTests
{
    private static readonly byte[] FakeMp4 = "generated-mp4"u8.ToArray();

    /// <summary>
    /// Valida permissão exigida no comando.
    /// </summary>
    [Fact]
    public void Command_DeveExigirSocialCopilotGenerate()
    {
        OrganicPostLifecycleCommandTestHost.AssertSocialCopilotPermission<GeneratePostVideoCommand>();
    }

    /// <summary>
    /// Reel aprovado grava durable, sonda e anexa o MP4.
    /// </summary>
    [Fact]
    public async Task Handle_ReelAprovado_DeveSondarEAnexarVideo()
    {
        var setup = CreateApprovedReel();
        var result = await setup.Handler.Handle(
            new GeneratePostVideoCommand(setup.Host.WorkspaceId, setup.Post.Id),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        setup.Post.Media.Should().ContainSingle();
        setup.Post.Media[0].MimeType.Should().Be(OrganicMediaMimeTypes.Mp4);
        setup.Post.Media[0].DurationMilliseconds.Should().Be(15_000);
        setup.Store.SavedCount.Should().Be(1);
        await setup.Host.UnitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// O MP4 gerado não queima legenda; o caption do post permanece para a rede.
    /// </summary>
    [Fact]
    public async Task Handle_ReelAprovado_DeveManterCaptionSemTextoQueimado()
    {
        var setup = CreateApprovedReel();
        var captionBefore = setup.Post.Caption;

        var result = await setup.Handler.Handle(
            new GeneratePostVideoCommand(setup.Host.WorkspaceId, setup.Post.Id),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        setup.Post.Caption.Should().Be(captionBefore);
        await setup.Generator.Received(1).GenerateAsync(
            Arg.Is<VideoBrief>(brief =>
                brief.ToPromptText().Contains("Não grave texto de legenda queimada no vídeo.")),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// A corrida VideoGeneration gera o vídeo sem RBAC de usuário.
    /// </summary>
    [Fact]
    public async Task Handle_CorridaSemUsuarioAutenticado_DeveGerarVideo()
    {
        var setup = CreateApprovedReel();
        setup.Host.CurrentUserContext.IsAuthenticated.Returns(false);
        setup.Host.CurrentUserContext.UserId.Returns((Guid?)null);

        var result = await setup.ExecuteHandler.Handle(
            new ExecutePostVideoGenerationCommand(setup.Host.WorkspaceId, setup.Post.Id),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        setup.Post.Media.Should().ContainSingle();
    }

    /// <summary>
    /// Post materializado em Draft devolve IdeaNotApproved.
    /// </summary>
    [Fact]
    public async Task Handle_DraftComIdeaId_DeveRetornarIdeaNotApproved()
    {
        var setup = CreateApprovedReel();
        var draft = OrganicPost.CreateEditorialDraft(
            setup.Host.WorkspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.Reel,
            ContentPillar.Authority,
            "Reel",
            new DateTime(2026, 11, 2, 10, 0, 0),
            "America/Sao_Paulo",
            Guid.NewGuid()).Value;
        setup.Host.PostRepository.AllPosts.Add(draft);

        var result = await setup.Handler.Handle(
            new GeneratePostVideoCommand(setup.Host.WorkspaceId, draft.Id),
            CancellationToken.None);

        result.Error.Code.Should().Be(SocialErrors.IdeaNotApproved.Code);
        await setup.Generator.DidNotReceive().GenerateAsync(Arg.Any<VideoBrief>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Formato de imagem recusa geração de vídeo.
    /// </summary>
    [Fact]
    public async Task Handle_FeedImage_DeveRetornarVideoGenerationFormatUnsupported()
    {
        var host = new OrganicPostLifecycleCommandTestHost();
        var post = host.SeedDraftPost();
        OrganicPostLifecycleCommandTestHost.AdvanceTo(post, OrganicPostStatus.Approved);
        var setup = CreateSetup(host, post, idea: null);

        var result = await setup.Handler.Handle(
            new GeneratePostVideoCommand(host.WorkspaceId, post.Id),
            CancellationToken.None);

        result.Error.Code.Should().Be(SocialErrors.VideoGenerationFormatUnsupported.Code);
    }

    /// <summary>
    /// Falha de put não altera o post.
    /// </summary>
    [Fact]
    public async Task Handle_FalhaDePut_NaoDeveAlterarPost()
    {
        var setup = CreateApprovedReel();
        setup.Store.FailNextSave = true;

        var result = await setup.Handler.Handle(
            new GeneratePostVideoCommand(setup.Host.WorkspaceId, setup.Post.Id),
            CancellationToken.None);

        result.Error.Code.Should().Be(StorageErrors.WriteFailed.Code);
        setup.Post.Media.Should().BeEmpty();
        await setup.Host.UnitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Falha de sonda apaga o objeto e não anexa mídia.
    /// </summary>
    [Fact]
    public async Task Handle_FalhaDeSonda_DeveApagarObjeto()
    {
        var setup = CreateApprovedReel(probeWidth: 1080, probeHeight: 1080);

        var result = await setup.Handler.Handle(
            new GeneratePostVideoCommand(setup.Host.WorkspaceId, setup.Post.Id),
            CancellationToken.None);

        result.Error.Code.Should().Be(SocialErrors.MediaAspectInvalid.Code);
        setup.Post.Media.Should().BeEmpty();
        setup.Store.SavedCount.Should().Be(0);
        setup.Store.DeletedKeys.Should().ContainSingle();
    }

    /// <summary>
    /// Duração fora do teto apaga o objeto.
    /// </summary>
    [Fact]
    public async Task Handle_DuracaoAcimaDoTeto_DeveRetornarVideoDurationInvalid()
    {
        var setup = CreateApprovedReel(durationMilliseconds: 16_000);

        var result = await setup.Handler.Handle(
            new GeneratePostVideoCommand(setup.Host.WorkspaceId, setup.Post.Id),
            CancellationToken.None);

        result.Error.Code.Should().Be(SocialErrors.VideoDurationInvalid.Code);
        setup.Post.Media.Should().BeEmpty();
        setup.Store.DeletedKeys.Should().ContainSingle();
    }

    /// <summary>
    /// Se o delete também falhar, o cliente vê erro estável sem nome de bucket.
    /// </summary>
    [Fact]
    public async Task Handle_SondaEDeleteFalhos_DeveRetornarErroEstavelSemBucket()
    {
        var setup = CreateApprovedReel(probeWidth: 1080, probeHeight: 1080);
        setup.Store.FailDelete = true;

        var result = await setup.Handler.Handle(
            new GeneratePostVideoCommand(setup.Host.WorkspaceId, setup.Post.Id),
            CancellationToken.None);

        result.Error.Code.Should().Be(SocialErrors.VideoGenerationFailed.Code);
        result.Error.Description.Should().NotContain("bucket");
        result.Error.Description.Should().NotContain("admetricspro");
        setup.Post.Media.Should().BeEmpty();
    }

    private static VideoSetup CreateApprovedReel(int probeWidth = 1080, int probeHeight = 1920, int durationMilliseconds = 15_000)
    {
        var host = new OrganicPostLifecycleCommandTestHost();
        var idea = ContentIdea.Create(
            new DateOnly(2026, 11, 2),
            OrganicPlatform.Instagram,
            OrganicPostFormat.Reel,
            ContentPillar.Authority,
            "Gancho",
            "Ângulo",
            "CTA",
            Guid.NewGuid(),
            "plan.d30.0",
            visualDirection: null,
            scenes: [new ContentIdeaScene("Abre no produto")],
            slides: null,
            forbiddenTerms: []).Value;
        var post = OrganicPost.CreateEditorialDraft(
            host.WorkspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.Reel,
            ContentPillar.Authority,
            "Reel aprovado",
            new DateTime(2026, 11, 2, 10, 0, 0),
            "America/Sao_Paulo",
            idea.Id).Value;
        post.AcceptMaterializedIdea().IsSuccess.Should().BeTrue();
        host.PostRepository.AllPosts.Add(post);
        var pack = ContentIdeaPack.CreateProposed(
            host.WorkspaceId,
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
        return CreateSetup(host, post, idea, pack, probeWidth, probeHeight, durationMilliseconds);
    }

    private static VideoSetup CreateSetup(
        OrganicPostLifecycleCommandTestHost host,
        OrganicPost post,
        ContentIdea? idea,
        ContentIdeaPack? pack = null,
        int probeWidth = 1080,
        int probeHeight = 1920,
        int durationMilliseconds = 15_000)
    {
        var generator = Substitute.For<ISocialVideoGenerator>();
        generator.GenerateAsync(Arg.Any<VideoBrief>(), Arg.Any<CancellationToken>())
            .Returns(Result<GeneratedSocialVideo>.Success(new GeneratedSocialVideo(FakeMp4, OrganicMediaMimeTypes.Mp4)));

        var probe = Substitute.For<IMediaProbe>();
        probe.ProbeAsync(Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result<MediaProbeResult>.Success(new MediaProbeResult(probeWidth, probeHeight, durationMilliseconds)));

        var packs = Substitute.For<IContentIdeaPackRepository>();
        if (idea is not null && pack is not null)
        {
            packs.GetByIdeaIdAsync(idea.Id, Arg.Any<CancellationToken>()).Returns(pack);
        }

        var brandVoiceRepository = Substitute.For<IBrandVoiceRepository>();
        brandVoiceRepository.GetByWorkspaceAsync(host.WorkspaceId, Arg.Any<CancellationToken>())
            .Returns(BrandVoiceProfile.Create(
                host.WorkspaceId, "Tom", "Persona", [], [], EmojiPolicy.Sparingly, 20, 40, 20, 25, 15).Value);
        var mediaUrlResolver = Substitute.For<IOrganicMediaPublicUrlResolver>();
        mediaUrlResolver.ResolvePublicUrl(Arg.Any<string>(), Arg.Any<string>())
            .Returns(Result<string>.Failure(SocialErrors.MediaPublicBaseUrlMissing));
        var store = new TrackingStore();

        var handler = new GeneratePostVideoCommandHandler(
            host.PostRepository,
            brandVoiceRepository,
            generator,
            probe,
            Substitute.For<IBrandLogoStore>(),
            store,
            mediaUrlResolver,
            host.UnitOfWork,
            host.TenantContextAccessor,
            host.CurrentUserContext,
            packs);
        var execute = new ExecutePostVideoGenerationCommandHandler(
            host.PostRepository,
            brandVoiceRepository,
            generator,
            probe,
            Substitute.For<IBrandLogoStore>(),
            store,
            mediaUrlResolver,
            host.UnitOfWork,
            host.TenantContextAccessor,
            host.CurrentUserContext,
            packs);

        return new VideoSetup(host, post, handler, execute, generator, store);
    }

    private sealed record VideoSetup(
        OrganicPostLifecycleCommandTestHost Host,
        OrganicPost Post,
        GeneratePostVideoCommandHandler Handler,
        ExecutePostVideoGenerationCommandHandler ExecuteHandler,
        ISocialVideoGenerator Generator,
        TrackingStore Store);

    private sealed class TrackingStore : IOrganicMediaStore
    {
        private readonly Dictionary<string, byte[]> _objects = new(StringComparer.Ordinal);

        public int SavedCount => _objects.Count;

        public List<string> DeletedKeys { get; } = [];

        public bool FailNextSave { get; set; }

        public bool FailDelete { get; set; }

        public Task<Result<string>> SaveAsync(
            Guid tenantId,
            Guid workspaceId,
            Guid assetId,
            Stream content,
            string contentType,
            OrganicMediaStorageTier tier,
            CancellationToken cancellationToken = default)
        {
            if (FailNextSave)
            {
                return Task.FromResult(Result<string>.Failure(StorageErrors.WriteFailed));
            }

            using var memory = new MemoryStream();
            content.CopyTo(memory);
            var key = $"organic-media/durable/{tenantId:N}/{workspaceId:N}/{assetId:N}";
            _objects[key] = memory.ToArray();
            return Task.FromResult(Result<string>.Success(key));
        }

        public Task<Result<Stream>> OpenReadAsync(string objectKey, CancellationToken cancellationToken = default)
        {
            if (!_objects.TryGetValue(objectKey, out var bytes))
            {
                return Task.FromResult(Result<Stream>.Failure(StorageErrors.ObjectNotFound));
            }

            return Task.FromResult(Result<Stream>.Success(new MemoryStream(bytes)));
        }

        public Task<Result> DeleteAsync(string objectKey, CancellationToken cancellationToken = default)
        {
            DeletedKeys.Add(objectKey);
            if (FailDelete)
            {
                return Task.FromResult(Result.Failure(StorageErrors.DeleteFailed));
            }

            _objects.Remove(objectKey);
            return Task.FromResult(Result.Success());
        }
    }
}
