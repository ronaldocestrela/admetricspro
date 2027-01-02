using Agents.Domain;
using FluentAssertions;
using NSubstitute;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;
using WebApi.AgentsRuns;
using Xunit;
using ContentPillar = SocialPublishing.Domain.Brand.ContentPillar;

namespace UnitTests.Backend.HostAgents;

/// <summary>
/// Testes do gate da proposta de vídeo.
/// </summary>
public sealed class VideoGenerationProposalGateTests
{
    /// <summary>
    /// JSON fino com post que já tem MP4 passa no gate.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_PostComMp4_DeveAceitar()
    {
        var post = SeedReelWithVideo();
        var posts = Substitute.For<IOrganicPostRepository>();
        posts.GetByIdAsync(post.Id, Arg.Any<CancellationToken>()).Returns(post);
        var gate = new VideoGenerationProposalGate(posts);
        var payload = $"{{\"schema\":\"{HostAgentRunExecutor.PostVideoSchema}\",\"postId\":\"{post.Id:D}\"}}";

        var result = await gate.EvaluateAsync(payload, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    /// <summary>
    /// Post sem mídia recusa a proposta.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_PostSemMidia_DeveRecusar()
    {
        var post = OrganicPost.CreateEditorialDraft(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.Reel,
            ContentPillar.Authority,
            "Reel",
            new DateTime(2026, 11, 2, 10, 0, 0),
            "America/Sao_Paulo").Value;
        post.SubmitForApproval().IsSuccess.Should().BeTrue();
        post.Approve().IsSuccess.Should().BeTrue();
        var posts = Substitute.For<IOrganicPostRepository>();
        posts.GetByIdAsync(post.Id, Arg.Any<CancellationToken>()).Returns(post);
        var gate = new VideoGenerationProposalGate(posts);
        var payload = $"{{\"schema\":\"{HostAgentRunExecutor.PostVideoSchema}\",\"postId\":\"{post.Id:D}\"}}";

        var result = await gate.EvaluateAsync(payload, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalInvalid.Code);
    }

    private static OrganicPost SeedReelWithVideo()
    {
        var post = OrganicPost.CreateEditorialDraft(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.Reel,
            ContentPillar.Authority,
            "Reel",
            new DateTime(2026, 11, 2, 10, 0, 0),
            "America/Sao_Paulo").Value;
        post.SubmitForApproval().IsSuccess.Should().BeTrue();
        post.Approve().IsSuccess.Should().BeTrue();
        post.ReplaceGeneratedVideo("reel.mp4", OrganicMediaMimeTypes.Mp4, 1080, 1920, 15_000).IsSuccess.Should().BeTrue();
        return post;
    }
}
