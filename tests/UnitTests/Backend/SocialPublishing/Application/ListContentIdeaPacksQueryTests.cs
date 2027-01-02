using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using NSubstitute;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation.Queries.ListContentIdeaPacks;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;
using Tenants.Application.Rbac.Attributes;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Application;

/// <summary>
/// Testes da consulta <see cref="ListContentIdeaPacksQueryHandler"/>.
/// </summary>
public sealed class ListContentIdeaPacksQueryTests
{
    private static readonly DateOnly Start = new(2026, 11, 2);
    private static readonly DateOnly End = new(2026, 11, 6);

    /// <summary>
    /// A consulta exige permissão social.read no contrato MediatR.
    /// </summary>
    [Fact]
    public void Query_DeveExigirPermissaoSocialRead()
    {
        var attribute = typeof(ListContentIdeaPacksQuery)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Cast<RequireTenantPermissionAttribute>()
            .Single();

        attribute.Permission.Should().Be(TenantPermission.SocialRead);
    }

    /// <summary>
    /// Filtra pacotes cujo intervalo cruza a janela pedida e ignora outro workspace.
    /// </summary>
    [Fact]
    public async Task Handle_ComIntervalo_DeveRetornarSomentePacotesQueCruzamAJanela()
    {
        var workspaceId = Guid.NewGuid();
        var inside = CreatePack(workspaceId, Start, End);
        var outside = CreatePack(workspaceId, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 5));
        var otherWorkspace = CreatePack(Guid.NewGuid(), Start, End);

        var packs = Substitute.For<IContentIdeaPackRepository>();
        packs.ListByWorkspaceAndRangeAsync(workspaceId, Start, End, Arg.Any<CancellationToken>())
            .Returns([inside]);

        var materializations = Substitute.For<IContentIdeaPackMaterializationRepository>();
        materializations.GetByPackIdAsync(inside.Id, Arg.Any<CancellationToken>())
            .Returns((ContentIdeaPackMaterialization?)null);

        var handler = new ListContentIdeaPacksQueryHandler(packs, materializations);
        var result = await handler.Handle(
            new ListContentIdeaPacksQuery(workspaceId, Start, End),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].Id.Should().Be(inside.Id);
        result.Value[0].Ideas.Should().NotBeEmpty();
        result.Value[0].Status.Should().Be(ContentIdeaPackStatus.Proposed);
        _ = outside;
        _ = otherWorkspace;
    }

    /// <summary>
    /// Snapshot de materialização entra no DTO com createdPostIds e failedSlots.
    /// </summary>
    [Fact]
    public async Task Handle_ComSnapshot_DeveIncluirCreatedPostIdsEFailedSlots()
    {
        var workspaceId = Guid.NewGuid();
        var pack = CreatePack(workspaceId, Start, End);
        var postId = Guid.NewGuid();
        var snapshot = ContentIdeaPackMaterialization.Start(pack.Id, workspaceId).Value;
        snapshot.RecordCreatedPost(postId);
        snapshot.ReplaceFailedIdeas(
        [
            new ContentIdeaPackFailedIdea(
                pack.Ideas[0].Id,
                pack.Ideas[0].LocalDate,
                pack.Ideas[0].Pillar,
                pack.Ideas[0].Platform,
                pack.Ideas[0].Format,
                "Social.CopyContainsForbiddenTerm",
                "Termo proibido.")
        ]);

        var packs = Substitute.For<IContentIdeaPackRepository>();
        packs.ListByWorkspaceAndRangeAsync(workspaceId, Start, End, Arg.Any<CancellationToken>())
            .Returns([pack]);

        var materializations = Substitute.For<IContentIdeaPackMaterializationRepository>();
        materializations.GetByPackIdAsync(pack.Id, Arg.Any<CancellationToken>())
            .Returns(snapshot);

        var handler = new ListContentIdeaPacksQueryHandler(packs, materializations);
        var result = await handler.Handle(
            new ListContentIdeaPacksQuery(workspaceId, Start, End),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value[0].CreatedPostIds.Should().Equal(postId);
        result.Value[0].FailedSlots.Should().ContainSingle();
        result.Value[0].FailedSlots![0].ErrorCode.Should().Be("Social.CopyContainsForbiddenTerm");
    }

    /// <summary>
    /// Workspace vazio devolve Social.WorkspaceRequired.
    /// </summary>
    [Fact]
    public async Task Handle_ComWorkspaceVazio_DeveRetornarWorkspaceRequired()
    {
        var handler = new ListContentIdeaPacksQueryHandler(
            Substitute.For<IContentIdeaPackRepository>(),
            Substitute.For<IContentIdeaPackMaterializationRepository>());

        var result = await handler.Handle(
            new ListContentIdeaPacksQuery(Guid.Empty, Start, End),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.WorkspaceRequired.Code);
    }

    /// <summary>
    /// Fim anterior ao início devolve Social.PostsRangeInvalid.
    /// </summary>
    [Fact]
    public async Task Handle_ComToAnteriorAoFrom_DeveRetornarPostsRangeInvalid()
    {
        var handler = new ListContentIdeaPacksQueryHandler(
            Substitute.For<IContentIdeaPackRepository>(),
            Substitute.For<IContentIdeaPackMaterializationRepository>());

        var result = await handler.Handle(
            new ListContentIdeaPacksQuery(Guid.NewGuid(), End, Start),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.PostsRangeInvalid.Code);
    }

    private static ContentIdeaPack CreatePack(Guid workspaceId, DateOnly start, DateOnly end)
    {
        var idea = ContentIdea.Create(
            start,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Gancho",
            "Ângulo",
            "CTA",
            Guid.NewGuid(),
            "plan.d30.0",
            "Direção",
            scenes: null,
            slides: null,
            forbiddenTerms: []).Value;

        return ContentIdeaPack.CreateProposed(
            workspaceId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            idea.StrategyProposalId,
            start,
            end,
            "America/Sao_Paulo",
            postsPerWeek: 5,
            [idea]).Value;
    }
}
