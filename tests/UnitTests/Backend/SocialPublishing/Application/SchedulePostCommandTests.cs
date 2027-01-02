using FluentAssertions;
using NSubstitute;
using SocialPublishing.Application.Posts.Commands.ApprovePost;
using SocialPublishing.Application.Posts.Commands.SchedulePost;
using SocialPublishing.Application.Posts.Commands.SubmitPostForApproval;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;
using SocialPublishing.Domain.Publications;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Application;

/// <summary>
/// Testes do comando <see cref="SchedulePostCommand"/>.
/// </summary>
public sealed class SchedulePostCommandTests
{
    /// <summary>
    /// Valida permissão exigida.
    /// </summary>
    [Fact]
    public void Command_DeveExigirSocialCopilotGenerate()
    {
        OrganicPostLifecycleCommandTestHost.AssertSocialCopilotPermission<SchedulePostCommand>();
    }

    /// <summary>
    /// Fluxo submit → approve → schedule cria job Pending e um commit.
    /// </summary>
    [Fact]
    public async Task Handle_FluxoCompleto_DeveCriarJobPendingEUmCommit()
    {
        var host = new OrganicPostLifecycleCommandTestHost();
        var post = host.SeedDraftPost();
        await new SubmitPostForApprovalCommandHandler(
            host.PostRepository,
            host.UnitOfWork,
            host.TenantContextAccessor,
            host.CurrentUserContext)
            .Handle(new SubmitPostForApprovalCommand(host.WorkspaceId, post.Id), CancellationToken.None);
        await new ApprovePostCommandHandler(
            host.PostRepository,
            NSubstitute.Substitute.For<global::SocialPublishing.Application.Abstractions.IOrganicMediaPublicUrlResolver>(),
            host.UnitOfWork,
            host.TenantContextAccessor,
            host.CurrentUserContext)
            .Handle(new ApprovePostCommand(host.WorkspaceId, post.Id), CancellationToken.None);
        host.PublicationJobRepository.AllJobs.Should().BeEmpty();

        var scheduleHandler = CreateScheduleHandler(host);
        var result = await scheduleHandler.Handle(
            new SchedulePostCommand(host.WorkspaceId, post.Id),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(OrganicPostStatus.Scheduled);
        host.PublicationJobRepository.AllJobs.Should().ContainSingle();
        host.PublicationJobRepository.AllJobs[0].Status.Should().Be(PublicationJobStatus.Pending);
        host.PublicationJobRepository.AllJobs[0].IdempotencyKey
            .Should().Be(PublicationJobKey.Build(post.Id, post.ScheduledAtUtc));
        await host.UnitOfWork.Received(3).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Approve sozinho não cria job.
    /// </summary>
    [Fact]
    public void Approve_Sozinho_NaoCriaJob()
    {
        var host = new OrganicPostLifecycleCommandTestHost();
        var post = host.SeedDraftPost();
        OrganicPostLifecycleCommandTestHost.AdvanceTo(post, OrganicPostStatus.Approved);

        host.PublicationJobRepository.AllJobs.Should().BeEmpty();
    }

    /// <summary>
    /// Schedule a partir de Draft retorna InvalidTransition sem job.
    /// </summary>
    [Fact]
    public async Task Handle_EmDraft_DeveRetornarInvalidTransitionSemJob()
    {
        var host = new OrganicPostLifecycleCommandTestHost();
        var post = host.SeedDraftPost();
        var handler = CreateScheduleHandler(host);

        var result = await handler.Handle(
            new SchedulePostCommand(host.WorkspaceId, post.Id),
            CancellationToken.None);

        result.Error.Code.Should().Be(SocialErrors.InvalidTransition.Code);
        host.PublicationJobRepository.AllJobs.Should().BeEmpty();
        await host.UnitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Schedule de Story aprovado recusa publicação e não cria job.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostFormat.StoryImage)]
    [InlineData(OrganicPostFormat.StoryVideo)]
    public async Task Handle_StoryAprovado_DeveRetornarPublishFormatUnsupportedSemJob(OrganicPostFormat format)
    {
        var host = new OrganicPostLifecycleCommandTestHost();
        var post = OrganicPost.CreateEditorialDraft(
            host.WorkspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            format,
            global::SocialPublishing.Domain.Brand.ContentPillar.Authority,
            "Story",
            new DateTime(2026, 6, 2, 10, 0, 0),
            "America/Sao_Paulo").Value;
        host.PostRepository.AllPosts.Add(post);
        OrganicPostLifecycleCommandTestHost.AdvanceTo(post, OrganicPostStatus.Approved);

        var result = await CreateScheduleHandler(host).Handle(
            new SchedulePostCommand(host.WorkspaceId, post.Id),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.PublishFormatUnsupported.Code);
        post.Status.Should().Be(OrganicPostStatus.Approved);
        host.PublicationJobRepository.AllJobs.Should().BeEmpty();
        await host.UnitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Formatos já publicados continuam criando job ao agendar.
    /// </summary>
    [Theory]
    [InlineData(OrganicPlatform.Instagram, OrganicPostFormat.FeedImage)]
    [InlineData(OrganicPlatform.Instagram, OrganicPostFormat.FeedCarousel)]
    [InlineData(OrganicPlatform.Instagram, OrganicPostFormat.Reel)]
    [InlineData(OrganicPlatform.TikTok, OrganicPostFormat.TikTokVideo)]
    public async Task Handle_FormatoPublicavel_DeveCriarJob(
        OrganicPlatform platform,
        OrganicPostFormat format)
    {
        var host = new OrganicPostLifecycleCommandTestHost();
        var post = OrganicPost.CreateEditorialDraft(
            host.WorkspaceId,
            Guid.NewGuid(),
            platform,
            format,
            global::SocialPublishing.Domain.Brand.ContentPillar.Authority,
            "Legenda",
            new DateTime(2026, 6, 2, 10, 0, 0),
            "America/Sao_Paulo").Value;
        host.PostRepository.AllPosts.Add(post);
        OrganicPostLifecycleCommandTestHost.AdvanceTo(post, OrganicPostStatus.Approved);

        var result = await CreateScheduleHandler(host).Handle(
            new SchedulePostCommand(host.WorkspaceId, post.Id),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(OrganicPostStatus.Scheduled);
        host.PublicationJobRepository.AllJobs.Should().ContainSingle();
    }

    /// <summary>
    /// Reel e TikTok com MP4 gerado válido seguem o schedule e abrem PublicationJob.
    /// </summary>
    [Theory]
    [InlineData(OrganicPlatform.Instagram, OrganicPostFormat.Reel)]
    [InlineData(OrganicPlatform.TikTok, OrganicPostFormat.TikTokVideo)]
    public async Task Handle_VideoGeradoValido_DeveCriarJob(OrganicPlatform platform, OrganicPostFormat format)
    {
        var host = new OrganicPostLifecycleCommandTestHost();
        var post = OrganicPost.CreateEditorialDraft(
            host.WorkspaceId,
            Guid.NewGuid(),
            platform,
            format,
            global::SocialPublishing.Domain.Brand.ContentPillar.Authority,
            "Vídeo",
            new DateTime(2026, 6, 2, 10, 0, 0),
            "America/Sao_Paulo").Value;
        host.PostRepository.AllPosts.Add(post);
        OrganicPostLifecycleCommandTestHost.AdvanceTo(post, OrganicPostStatus.Approved);
        post.ReplaceGeneratedVideo("reel.mp4", OrganicMediaMimeTypes.Mp4, 1080, 1920, 15_000).IsSuccess.Should().BeTrue();

        var result = await CreateScheduleHandler(host).Handle(
            new SchedulePostCommand(host.WorkspaceId, post.Id),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(OrganicPostStatus.Scheduled);
        host.PublicationJobRepository.AllJobs.Should().ContainSingle();
    }

    /// <summary>
    /// Story com MP4 gerado válido continua sem PublicationJob.
    /// </summary>
    [Fact]
    public async Task Handle_StoryVideoComMp4_DeveRetornarPublishFormatUnsupported()
    {
        var host = new OrganicPostLifecycleCommandTestHost();
        var post = OrganicPost.CreateEditorialDraft(
            host.WorkspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.StoryVideo,
            global::SocialPublishing.Domain.Brand.ContentPillar.Authority,
            "Story",
            new DateTime(2026, 6, 2, 10, 0, 0),
            "America/Sao_Paulo").Value;
        host.PostRepository.AllPosts.Add(post);
        OrganicPostLifecycleCommandTestHost.AdvanceTo(post, OrganicPostStatus.Approved);
        post.ReplaceGeneratedVideo("story.mp4", OrganicMediaMimeTypes.Mp4, 1080, 1920, 15_000).IsSuccess.Should().BeTrue();

        var result = await CreateScheduleHandler(host).Handle(
            new SchedulePostCommand(host.WorkspaceId, post.Id),
            CancellationToken.None);

        result.Error.Code.Should().Be(SocialErrors.PublishFormatUnsupported.Code);
        host.PublicationJobRepository.AllJobs.Should().BeEmpty();
        post.Status.Should().Be(OrganicPostStatus.Approved);
    }

    private static SchedulePostCommandHandler CreateScheduleHandler(OrganicPostLifecycleCommandTestHost host) =>
        new(
            host.PostRepository,
            host.PublicationJobRepository,
            host.UnitOfWork,
            host.TenantContextAccessor,
            host.CurrentUserContext,
            host.TimeProvider);
}
