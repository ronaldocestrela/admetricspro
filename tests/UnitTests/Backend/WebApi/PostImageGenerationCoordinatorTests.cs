using Agents.Application.Abstractions;
using Agents.Application.Runs.Commands.EnqueueAgentRun;
using Agents.Application.Runs.DTOs;
using Agents.Domain;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Application.Tenants.Queries.GetTenantAgentUsageCeilings;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Domain.Tenants;
using BuildingBlocks.Infrastructure.MultiTenancy;
using FluentAssertions;
using NSubstitute;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;
using Tenants.Application.Rbac.Models;
using Tenants.Application.Rbac.Services;
using UnitTests.Backend.SocialPublishing.Application;
using WebApi.Social;
using Xunit;
using ContentPillar = SocialPublishing.Domain.Brand.ContentPillar;

namespace UnitTests.Backend.HostAgents;

/// <summary>
/// Testes do coordenador da corrida de imagem de carrossel e Story.
/// </summary>
public sealed class PostImageGenerationCoordinatorTests
{
    /// <summary>
    /// Carrossel aprovado reserva uma imagem por slide e enfileira ImageGeneration.
    /// </summary>
    [Fact]
    public async Task GenerateAsync_CarrosselAprovado_DeveReservarPorSlide()
    {
        var setup = CreateApprovedCarousel();
        EnqueueAgentRunCommand? captured = null;
        setup.Enqueue.EnqueueAsync(Arg.Any<EnqueueAgentRunCommand>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                captured = call.Arg<EnqueueAgentRunCommand>();
                return Result<EnqueueAgentRunDto>.Success(
                    new EnqueueAgentRunDto(Guid.NewGuid(), AgentRunStatus.Queued, 1));
            });

        var result = await setup.Coordinator.GenerateAsync(
            setup.Host.WorkspaceId,
            setup.Post.Id,
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.Kind.Should().Be(AgentKind.ImageGeneration);
        captured.ReservedImageUnits.Should().Be(2);
        captured.InputHash.Should().Be(setup.Post.Id.ToString("N"));
    }

    /// <summary>
    /// Flag desligada devolve Agents.AgentDisabled sem enfileirar.
    /// </summary>
    [Fact]
    public async Task GenerateAsync_FlagDesligada_DeveRetornarAgentDisabled()
    {
        var setup = CreateApprovedCarousel();
        setup.Features.IsRunEnabledAsync(Arg.Any<Guid>(), AgentKind.ImageGeneration, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await setup.Coordinator.GenerateAsync(
            setup.Host.WorkspaceId,
            setup.Post.Id,
            CancellationToken.None);

        result.Error.Code.Should().Be(AgentsErrors.AgentDisabled.Code);
        await setup.Enqueue.DidNotReceive()
            .EnqueueAsync(Arg.Any<EnqueueAgentRunCommand>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Post materializado em Draft devolve IdeaNotApproved.
    /// </summary>
    [Fact]
    public async Task GenerateAsync_DraftComIdeaId_DeveRetornarIdeaNotApproved()
    {
        var setup = CreateApprovedCarousel();
        var draft = OrganicPost.CreateEditorialDraft(
            setup.Host.WorkspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.StoryImage,
            ContentPillar.Authority,
            "Story",
            new DateTime(2026, 11, 2, 10, 0, 0),
            "America/Sao_Paulo",
            Guid.NewGuid()).Value;
        setup.Host.PostRepository.AllPosts.Add(draft);

        var result = await setup.Coordinator.GenerateAsync(
            setup.Host.WorkspaceId,
            draft.Id,
            CancellationToken.None);

        result.Error.Code.Should().Be(SocialErrors.IdeaNotApproved.Code);
    }

    private static CoordinatorSetup CreateApprovedCarousel()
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

        var packs = Substitute.For<IContentIdeaPackRepository>();
        packs.GetByIdeaIdAsync(idea.Id, Arg.Any<CancellationToken>()).Returns(pack);

        var features = Substitute.For<IAgentsFeaturePolicy>();
        features.IsRunEnabledAsync(Arg.Any<Guid>(), AgentKind.ImageGeneration, Arg.Any<CancellationToken>())
            .Returns(true);

        var enqueue = Substitute.For<IAgentRunEnqueueService>();
        var runs = Substitute.For<IAgentRunRepository>();
        var bus = Substitute.For<ICommandBus>();
        bus.QueryAsync(Arg.Any<GetTenantAgentUsageCeilingsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result<TenantAgentUsageCeilingsDto>.Success(
                new TenantAgentUsageCeilingsDto("Pro", 1_000_000, 200, 1_800, 100)));

        var permissions = Substitute.For<IPermissionEvaluator>();
        permissions.HasPermissionAsync(
                Arg.Any<Guid>(),
                TenantPermission.SocialCopilotGenerate,
                Arg.Any<PermissionContext>(),
                Arg.Any<CancellationToken>())
            .Returns(Result<bool>.Success(true));

        var coordinator = new PostImageGenerationCoordinator(
            bus,
            host.PostRepository,
            packs,
            features,
            enqueue,
            runs,
            host.TenantContextAccessor,
            host.CurrentUserContext,
            permissions);

        return new CoordinatorSetup(host, post, coordinator, enqueue, features);
    }

    private sealed record CoordinatorSetup(
        OrganicPostLifecycleCommandTestHost Host,
        OrganicPost Post,
        PostImageGenerationCoordinator Coordinator,
        IAgentRunEnqueueService Enqueue,
        IAgentsFeaturePolicy Features);
}
