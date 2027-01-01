using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using NSubstitute;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation.Commands.AcceptMaterializedIdea;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Application;

/// <summary>
/// Testes do aceite de post materializado a partir de pacote aprovado (roadmap 02, fase 4).
/// </summary>
public sealed class AcceptMaterializedIdeaCommandTests
{
    private static readonly Guid StrategyId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    /// <summary>
    /// Post Draft com ideia e pacote aprovado vai a Approved.
    /// </summary>
    [Fact]
    public async Task Handle_PacoteAprovadoComLegenda_DeveAprovarPost()
    {
        var host = CreateHost(ContentIdeaPackStatus.Approved);
        var handler = host.Handler;

        var result = await handler.Handle(
            new AcceptMaterializedIdeaCommand(host.WorkspaceId, host.Post.Id),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        host.Post.Status.Should().Be(OrganicPostStatus.Approved);
        await host.UnitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Segunda chamada em post já aprovado é idempotente.
    /// </summary>
    [Fact]
    public async Task Handle_JaApproved_DeveSerIdempotente()
    {
        var host = CreateHost(ContentIdeaPackStatus.Approved);
        host.Post.AcceptMaterializedIdea().IsSuccess.Should().BeTrue();

        var result = await host.Handler.Handle(
            new AcceptMaterializedIdeaCommand(host.WorkspaceId, host.Post.Id),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        host.Post.Status.Should().Be(OrganicPostStatus.Approved);
    }

    /// <summary>
    /// Pacote que não está aprovado recusa o aceite.
    /// </summary>
    [Fact]
    public async Task Handle_PacoteProposed_DeveRetornarIdeaNotApproved()
    {
        var host = CreateHost(ContentIdeaPackStatus.Proposed);

        var result = await host.Handler.Handle(
            new AcceptMaterializedIdeaCommand(host.WorkspaceId, host.Post.Id),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaNotApproved.Code);
        host.Post.Status.Should().Be(OrganicPostStatus.Draft);
        await host.UnitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Post sem ideia de origem não usa este aceite.
    /// </summary>
    [Fact]
    public async Task Handle_SemIdeaId_DeveRetornarIdeaNotApproved()
    {
        var posts = new OrganicPostLifecycleCommandTestHost();
        var post = posts.SeedDraftPost();
        var packs = Substitute.For<IContentIdeaPackRepository>();
        var handler = new AcceptMaterializedIdeaCommandHandler(posts.PostRepository, packs, posts.UnitOfWork);

        var result = await handler.Handle(
            new AcceptMaterializedIdeaCommand(posts.WorkspaceId, post.Id),
            CancellationToken.None);

        result.Error.Code.Should().Be(SocialErrors.IdeaNotApproved.Code);
    }

    private static TestHost CreateHost(ContentIdeaPackStatus packStatus)
    {
        var workspaceId = Guid.NewGuid();
        var idea = ContentIdea.Create(
            new DateOnly(2026, 11, 2),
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
        var pack = ContentIdeaPack.CreateProposed(
            workspaceId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            StrategyId,
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            "America/Sao_Paulo",
            5,
            [idea]).Value;
        if (packStatus is ContentIdeaPackStatus.PendingApproval or ContentIdeaPackStatus.Approved)
        {
            pack.SubmitForApproval().IsSuccess.Should().BeTrue();
        }

        if (packStatus == ContentIdeaPackStatus.Approved)
        {
            pack.Approve().IsSuccess.Should().BeTrue();
        }

        var post = OrganicPost.CreateEditorialDraft(
            workspaceId,
            Guid.Empty,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Legenda materializada",
            new DateTime(2026, 11, 2, 10, 0, 0),
            "America/Sao_Paulo",
            idea.Id).Value;

        var postRepository = new OrganicPostLifecycleCommandTestHost();
        postRepository.PostRepository.AllPosts.Add(post);
        var packs = Substitute.For<IContentIdeaPackRepository>();
        packs.GetByIdeaIdAsync(idea.Id, Arg.Any<CancellationToken>()).Returns(pack);
        var unitOfWork = Substitute.For<ISocialPublishingUnitOfWork>();

        return new TestHost(
            workspaceId,
            post,
            unitOfWork,
            new AcceptMaterializedIdeaCommandHandler(postRepository.PostRepository, packs, unitOfWork));
    }

    private sealed record TestHost(
        Guid WorkspaceId,
        OrganicPost Post,
        ISocialPublishingUnitOfWork UnitOfWork,
        AcceptMaterializedIdeaCommandHandler Handler);
}
