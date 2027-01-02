using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Infrastructure.MultiTenancy;
using FluentAssertions;
using NSubstitute;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Approvals;
using SocialPublishing.Application.Approvals.Queries.GetPublicApprovalBoard;
using SocialPublishing.Application.Ideation;
using SocialPublishing.Application.Ideation.Commands.DecideIdeaPack;
using SocialPublishing.Application.Ideation.Commands.DropContentIdea;
using SocialPublishing.Application.Ideation.Commands.MaterializeIdeaPack;
using SocialPublishing.Application.Ideation.Commands.ReviseContentIdea;
using SocialPublishing.Application.Ideation.Commands.SubmitIdeaPack;
using SocialPublishing.Application.Planning.Commands.GenerateSlotCopy;
using SocialPublishing.Application.Planning.DTOs;
using SocialPublishing.Application.Traction;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Approvals;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Planning;
using SocialPublishing.Domain.Posts;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Application;

/// <summary>
/// Testes de revisão, envio, decisão e materialização do pacote de ideias (roadmap 02, fase 3).
/// </summary>
public sealed class IdeaPackApprovalCommandTests
{
    private static readonly Guid StrategyId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
    private static readonly DateOnly Start = new(2026, 11, 2);
    private static readonly DateOnly End = new(2026, 11, 6);

    /// <summary>
    /// Revisão em Proposed atualiza o gancho.
    /// </summary>
    [Fact]
    public async Task Revise_EmProposed_DeveAtualizarGancho()
    {
        var host = CreateHost();
        var idea = host.Pack.Ideas[0];

        var result = await host.Revise.Handle(
            new ReviseContentIdeaCommand(
                host.Pack.WorkspaceId,
                host.Pack.Id,
                idea.Id,
                "Novo gancho",
                idea.Angle,
                idea.Cta,
                idea.VisualDirection,
                idea.Scenes,
                idea.Slides),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        host.Pack.Ideas[0].Hook.Should().Be("Novo gancho");
    }

    /// <summary>
    /// Revisão de pacote aprovado falha com transição inválida.
    /// </summary>
    [Fact]
    public async Task Revise_EmApproved_DeveRetornarInvalidTransition()
    {
        var host = CreateHost();
        host.Pack.SubmitForApproval();
        host.Pack.Approve();

        var result = await host.Revise.Handle(
            new ReviseContentIdeaCommand(
                host.Pack.WorkspaceId,
                host.Pack.Id,
                host.Pack.Ideas[0].Id,
                "Outro",
                "Ângulo",
                "CTA",
                "Direção",
                null,
                null),
            CancellationToken.None);

        result.Error.Code.Should().Be(SocialErrors.InvalidTransition.Code);
    }

    /// <summary>
    /// Termo proibido na revisão devolve IdeaPackInvalid e mantém o texto anterior.
    /// </summary>
    [Fact]
    public async Task Revise_ComTermoProibido_DeveRetornarIdeaPackInvalid()
    {
        var host = CreateHost(forbidden: ["proibido"]);
        var original = host.Pack.Ideas[0].Hook;

        var result = await host.Revise.Handle(
            new ReviseContentIdeaCommand(
                host.Pack.WorkspaceId,
                host.Pack.Id,
                host.Pack.Ideas[0].Id,
                "Texto proibido aqui",
                "Ângulo",
                "CTA",
                "Direção",
                null,
                null),
            CancellationToken.None);

        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
        host.Pack.Ideas[0].Hook.Should().Be(original);
    }

    /// <summary>
    /// Drop que quebra a quota de pilares recusa e restaura a ideia.
    /// </summary>
    [Fact]
    public async Task Drop_QueQuebraQuota_DeveRetornarIdeaPackInvalidEManterIdeia()
    {
        var host = CreateHost();
        var ideaId = host.Pack.Ideas[0].Id;

        var result = await host.Drop.Handle(
            new DropContentIdeaCommand(host.Pack.WorkspaceId, host.Pack.Id, ideaId),
            CancellationToken.None);

        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
        host.Pack.Ideas.Should().OnlyContain(idea => !idea.Dropped);
    }

    /// <summary>
    /// Proposed vai para PendingApproval.
    /// </summary>
    [Fact]
    public async Task Submit_DeProposed_DeveIrParaPendingApproval()
    {
        var host = CreateHost();

        var result = await host.Submit.Handle(
            new SubmitIdeaPackCommand(host.Pack.WorkspaceId, host.Pack.Id),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(ContentIdeaPackStatus.PendingApproval);
        result.Value.PlainToken.Should().NotBeNullOrWhiteSpace();
        result.Value.RelativePath.Should().StartWith("/approve/");
        host.Links.AllLinks.Should().ContainSingle();
        host.Links.AllLinks[0].TokenHash.Should().HaveLength(64);
        host.Links.AllLinks[0].TokenHash.Should().NotBe(result.Value.PlainToken);
    }

    /// <summary>
    /// Pacote só com ideias dropadas não envia.
    /// </summary>
    [Fact]
    public async Task Submit_SoComIdeiasDropadas_DeveFalhar()
    {
        var host = CreateHost();
        foreach (var idea in host.Pack.Ideas)
        {
            host.Pack.DropIdea(idea.Id);
        }

        var result = await host.Submit.Handle(
            new SubmitIdeaPackCommand(host.Pack.WorkspaceId, host.Pack.Id),
            CancellationToken.None);

        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
        host.Pack.Status.Should().Be(ContentIdeaPackStatus.Proposed);
    }

    /// <summary>
    /// Com link ativo o submit não rotaciona o token.
    /// </summary>
    [Fact]
    public async Task Submit_ComLinkAtivo_NaoDeveRotacionarToken()
    {
        var host = CreateHost();
        var existing = ApprovalLink.Create(
            host.Pack.WorkspaceId,
            new string('a', 64),
            host.Now.AddDays(3),
            host.Now).Value;
        host.Links.AllLinks.Add(existing);

        var result = await host.Submit.Handle(
            new SubmitIdeaPackCommand(host.Pack.WorkspaceId, host.Pack.Id),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PlainToken.Should().BeNull();
        host.Links.AllLinks.Should().ContainSingle();
        host.Pack.Status.Should().Be(ContentIdeaPackStatus.PendingApproval);
    }

    /// <summary>
    /// Aprovar leva o pacote a Approved sem criar post nesta transição.
    /// </summary>
    [Fact]
    public async Task Decide_Approve_DeveIrParaApprovedSemMaterializar()
    {
        var host = CreateHost();
        host.Pack.SubmitForApproval();

        var result = await host.Decide.Handle(
            new DecideIdeaPackCommand(
                host.Pack.WorkspaceId,
                host.Pack.Id,
                IdeaPackDecision.Approve,
                null,
                FromPublicPortal: true),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        host.Pack.Status.Should().Be(ContentIdeaPackStatus.Approved);
        host.Posts.AllPosts.Should().BeEmpty();
    }

    /// <summary>
    /// Recusar sem comentário falha; com comentário vai a Rejected.
    /// </summary>
    [Fact]
    public async Task Decide_Reject_ExigeComentario()
    {
        var host = CreateHost();
        host.Pack.SubmitForApproval();

        var missing = await host.Decide.Handle(
            new DecideIdeaPackCommand(
                host.Pack.WorkspaceId,
                host.Pack.Id,
                IdeaPackDecision.Reject,
                null,
                FromPublicPortal: true),
            CancellationToken.None);
        missing.Error.Code.Should().Be(SocialErrors.ApprovalCommentRequired.Code);

        var rejected = await host.Decide.Handle(
            new DecideIdeaPackCommand(
                host.Pack.WorkspaceId,
                host.Pack.Id,
                IdeaPackDecision.Reject,
                "Fora do tom",
                FromPublicPortal: true),
            CancellationToken.None);

        rejected.IsSuccess.Should().BeTrue();
        host.Pack.Status.Should().Be(ContentIdeaPackStatus.Rejected);
        host.Posts.AllPosts.Should().BeEmpty();
    }

    /// <summary>
    /// Pedido de ajuste vai a ChangesRequested sem criar post.
    /// </summary>
    [Fact]
    public async Task Decide_RequestChanges_DeveIrParaChangesRequested()
    {
        var host = CreateHost();
        host.Pack.SubmitForApproval();

        var result = await host.Decide.Handle(
            new DecideIdeaPackCommand(
                host.Pack.WorkspaceId,
                host.Pack.Id,
                IdeaPackDecision.RequestChanges,
                "Ajustar CTA",
                FromPublicPortal: true),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        host.Pack.Status.Should().Be(ContentIdeaPackStatus.ChangesRequested);
        host.Posts.AllPosts.Should().BeEmpty();
    }

    /// <summary>
    /// Com portal obrigatório a decisão autenticada é recusada.
    /// </summary>
    [Fact]
    public async Task Decide_AgenciaComPortalObrigatorio_DeveRetornarForbidden()
    {
        var host = CreateHost(portalRequired: true);
        host.Pack.SubmitForApproval();

        var result = await host.Decide.Handle(
            new DecideIdeaPackCommand(
                host.Pack.WorkspaceId,
                host.Pack.Id,
                IdeaPackDecision.Approve,
                null,
                FromPublicPortal: false),
            CancellationToken.None);

        result.Error.Code.Should().Be("Auth.Forbidden");
        host.Pack.Status.Should().Be(ContentIdeaPackStatus.PendingApproval);
    }

    /// <summary>
    /// Com portal dispensado a agência decide pelo mesmo comando.
    /// </summary>
    [Fact]
    public async Task Decide_AgenciaComPortalDispensado_DeveAprovar()
    {
        var host = CreateHost(portalRequired: false);
        host.Pack.SubmitForApproval();

        var result = await host.Decide.Handle(
            new DecideIdeaPackCommand(
                host.Pack.WorkspaceId,
                host.Pack.Id,
                IdeaPackDecision.Approve,
                null,
                FromPublicPortal: false),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        host.Pack.Status.Should().Be(ContentIdeaPackStatus.Approved);
    }

    /// <summary>
    /// Materialização só aceita pacote aprovado e é idempotente por ideaId.
    /// </summary>
    [Fact]
    public async Task Materialize_PacoteAprovado_DeveCriarDraftsIdempotentes()
    {
        var host = CreateHost();
        host.Pack.SubmitForApproval();
        host.Pack.Approve();

        var first = await host.Materialize.Handle(
            new MaterializeIdeaPackCommand(host.Pack.WorkspaceId, host.Pack.Id),
            CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        first.Value.CreatedPostIds.Should().HaveCount(5);
        host.Posts.AllPosts.Should().OnlyContain(post => post.Status == OrganicPostStatus.Draft);
        host.Posts.AllPosts.Should().OnlyContain(post => post.IdeaId != null);
        host.Posts.AllPosts.Should().OnlyContain(post => post.Media.Count == 0);

        var second = await host.Materialize.Handle(
            new MaterializeIdeaPackCommand(host.Pack.WorkspaceId, host.Pack.Id),
            CancellationToken.None);

        second.IsSuccess.Should().BeTrue();
        host.Posts.AllPosts.Should().HaveCount(5);
        host.CopyCommands.Should().OnlyContain(command => !string.IsNullOrWhiteSpace(command.IdeaHook));
    }

    /// <summary>
    /// Falha de cópia entra em failedSlots e preserva posts já criados.
    /// </summary>
    [Fact]
    public async Task Materialize_FalhaDeCopia_DeveRegistrarFailedSlots()
    {
        var host = CreateHost(failCopyOnCall: 3);
        host.Pack.SubmitForApproval();
        host.Pack.Approve();

        var result = await host.Materialize.Handle(
            new MaterializeIdeaPackCommand(host.Pack.WorkspaceId, host.Pack.Id),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.CreatedPostIds.Should().HaveCount(4);
        result.Value.FailedIdeas.Should().ContainSingle();
        host.Posts.AllPosts.Should().HaveCount(4);
    }

    /// <summary>
    /// Pacote que não está Approved não materializa.
    /// </summary>
    [Fact]
    public async Task Materialize_PacoteProposed_DeveRetornarInvalidTransition()
    {
        var host = CreateHost();

        var result = await host.Materialize.Handle(
            new MaterializeIdeaPackCommand(host.Pack.WorkspaceId, host.Pack.Id),
            CancellationToken.None);

        result.Error.Code.Should().Be(SocialErrors.InvalidTransition.Code);
    }

    /// <summary>
    /// Quadro público lista ideias ativas sem custo, modelo ou prompt.
    /// </summary>
    [Fact]
    public async Task GetBoard_ComPacotePendente_DeveExporIdeiasSemCamposInternos()
    {
        var host = CreateHost();
        host.Pack.SubmitForApproval();
        var dropped = host.Pack.Ideas[0];
        dropped.MarkDropped();

        var plainToken = ApprovalTokenHasher.GeneratePlainToken(out var bytes);
        var hash = ApprovalTokenHasher.HashBytes(bytes);
        host.Links.AllLinks.Add(ApprovalLink.Create(host.Pack.WorkspaceId, hash, host.Now.AddDays(2), host.Now).Value);

        var tenant = new TenantContextAccessor
        {
            TenantContext = TenantContext.Create(Guid.NewGuid(), "agencia", TenantResolutionSource.Header),
        };
        var handler = new GetPublicApprovalBoardQueryHandler(
            host.Links,
            host.Posts,
            host.Packs,
            tenant,
            host.Time);

        var result = await handler.Handle(new GetPublicApprovalBoardQuery(plainToken), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IdeaPacks.Should().ContainSingle();
        result.Value.IdeaPacks[0].Ideas.Should().HaveCount(4);
        result.Value.IdeaPacks[0].Ideas.Should().NotContain(idea => idea.Id == dropped.Id);
        var json = System.Text.Json.JsonSerializer.Serialize(result.Value.IdeaPacks);
        json.Should().NotContain("prompt");
        json.Should().NotContain("model");
        json.Should().NotContain("cost");
    }

    private static TestHost CreateHost(IEnumerable<string>? forbidden = null, bool portalRequired = true, int? failCopyOnCall = null)
    {
        var workspaceId = Guid.NewGuid();
        var profile = BrandVoiceProfile.Create(
            workspaceId,
            "Tom",
            "Persona",
            ["https://example.com"],
            forbidden ?? [],
            EmojiPolicy.Allowed,
            20,
            40,
            20,
            25,
            15).Value;
        var pack = CreateValidPack(workspaceId, profile);
        var packs = new InMemoryPackRepository();
        packs.Items.Add(pack);
        var links = new InMemoryApprovalLinkRepository();
        var posts = new InMemoryPostRepository();
        var materializations = new InMemoryMaterializationRepository();
        var connections = new InMemoryConnectionRepository();
        connections.Items.Add(OrganicConnection.Create(
            workspaceId,
            OrganicPlatform.Instagram,
            "ig-1",
            "Instagram",
            "scope",
            "cipher").Value);
        var unitOfWork = Substitute.For<ISocialPublishingUnitOfWork>();
        unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(1);
        var review = Substitute.For<IContentIdeaPackReviewContext>();
        review.LoadAsync(workspaceId, StrategyId, Arg.Any<CancellationToken>())
            .Returns(Result<ContentIdeaPackReviewDossier>.Success(
                new ContentIdeaPackReviewDossier(
                    profile,
                    [],
                    new HashSet<OrganicPlatform> { OrganicPlatform.Instagram, OrganicPlatform.FacebookPage, OrganicPlatform.TikTok },
                    StrategyCitationKeys.FromPlanCounts(1, 1, 1))));
        var policy = Substitute.For<IWorkspaceClientApprovalPolicy>();
        policy.IsClientApprovalRequiredAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns(Result<bool>.Success(portalRequired));
        var now = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);
        var time = new FixedTimeProvider(now);
        var copyCommands = new List<GenerateSlotCopyCommand>();
        var sender = Substitute.For<ICommandBus>();
        var copyCalls = 0;
        sender.SendAsync(Arg.Any<GenerateSlotCopyCommand>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var command = call.Arg<GenerateSlotCopyCommand>();
                copyCommands.Add(command);
                copyCalls++;
                if (failCopyOnCall == copyCalls)
                {
                    return Result<GeneratedCopyDto>.Failure(SocialErrors.CopyGenerationFailed);
                }

                return Result<GeneratedCopyDto>.Success(
                    new GeneratedCopyDto(
                        "Legenda da ideia",
                        new GeneratedHashtagGroupsDto(["marca"], [], []),
                        command.Platform,
                        command.Pillar,
                        []));
            });

        return new TestHost(
            pack,
            packs,
            links,
            posts,
            time,
            now,
            copyCommands,
            new ReviseContentIdeaCommandHandler(packs, review, unitOfWork),
            new DropContentIdeaCommandHandler(packs, review, unitOfWork),
            new SubmitIdeaPackCommandHandler(packs, links, unitOfWork, time),
            new DecideIdeaPackCommandHandler(packs, policy, unitOfWork),
            new MaterializeIdeaPackCommandHandler(packs, materializations, connections, posts, unitOfWork, sender));
    }

    private static ContentIdeaPack CreateValidPack(Guid workspaceId, BrandVoiceProfile profile)
    {
        var expected = EditorialCalendarPlanner.ComputeExpectedPillarCounts(5, profile.PillarWeights);
        var pillars = new List<ContentPillar>();
        foreach (ContentPillar pillar in Enum.GetValues<ContentPillar>())
        {
            for (var i = 0; i < expected[pillar]; i++)
            {
                pillars.Add(pillar);
            }
        }

        var ideas = new List<ContentIdea>();
        for (var i = 0; i < 5; i++)
        {
            ideas.Add(ContentIdea.Create(
                Start.AddDays(i),
                OrganicPlatform.Instagram,
                OrganicPostFormat.FeedImage,
                pillars[i],
                "Gancho",
                "Ângulo",
                "CTA",
                StrategyId,
                "plan.d30.0",
                "Direção visual",
                scenes: null,
                slides: null,
                forbiddenTerms: []).Value);
        }

        return ContentIdeaPack.CreateProposed(
            workspaceId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            StrategyId,
            Start,
            End,
            "America/Sao_Paulo",
            5,
            ideas).Value;
    }

    private sealed record TestHost(
        ContentIdeaPack Pack,
        InMemoryPackRepository Packs,
        InMemoryApprovalLinkRepository Links,
        InMemoryPostRepository Posts,
        TimeProvider Time,
        DateTime Now,
        List<GenerateSlotCopyCommand> CopyCommands,
        ReviseContentIdeaCommandHandler Revise,
        DropContentIdeaCommandHandler Drop,
        SubmitIdeaPackCommandHandler Submit,
        DecideIdeaPackCommandHandler Decide,
        MaterializeIdeaPackCommandHandler Materialize);

    private sealed class FixedTimeProvider(DateTime utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utcNow, TimeSpan.Zero);
    }

    private sealed class InMemoryPackRepository : IContentIdeaPackRepository
    {
        public List<ContentIdeaPack> Items { get; } = [];

        public Task<ContentIdeaPack?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(item => item.Id == id));

        public Task<ContentIdeaPack?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(item => item.RunId == runId));

        public Task<IReadOnlyList<ContentIdeaPack>> ListApprovedByWorkspaceAndRangeAsync(
            Guid workspaceId,
            DateOnly rangeStart,
            DateOnly rangeEnd,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ContentIdeaPack>>(
                Items.Where(item => item.WorkspaceId == workspaceId && item.Status == ContentIdeaPackStatus.Approved).ToList());

        public Task AddAsync(ContentIdeaPack pack, CancellationToken cancellationToken = default)
        {
            Items.Add(pack);
            return Task.CompletedTask;
        }

        public Task DeleteAsync(ContentIdeaPack pack, CancellationToken cancellationToken = default)
        {
            Items.Remove(pack);
            return Task.CompletedTask;
        }

        public Task<ContentIdeaPack?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
            GetByIdAsync(id, cancellationToken);

        public Task UpdateAsync(ContentIdeaPack pack, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<ContentIdeaPack>> ListByWorkspaceAndStatusAsync(
            Guid workspaceId,
            ContentIdeaPackStatus status,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ContentIdeaPack>>(
                Items.Where(item => item.WorkspaceId == workspaceId && item.Status == status).ToList());
    }

    private sealed class InMemoryMaterializationRepository : IContentIdeaPackMaterializationRepository
    {
        private readonly List<ContentIdeaPackMaterialization> _items = [];

        public Task<ContentIdeaPackMaterialization?> GetByPackIdAsync(Guid packId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(item => item.PackId == packId));

        public Task AddAsync(ContentIdeaPackMaterialization materialization, CancellationToken cancellationToken = default)
        {
            _items.Add(materialization);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(ContentIdeaPackMaterialization materialization, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class InMemoryPostRepository : IOrganicPostRepository
    {
        public List<OrganicPost> AllPosts { get; } = [];

        public Task<OrganicPost?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(AllPosts.FirstOrDefault(post => post.Id == id));

        public Task<IReadOnlyList<OrganicPost>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OrganicPost>>(AllPosts.Where(post => post.WorkspaceId == workspaceId).ToList());

        public Task<IReadOnlyList<OrganicPost>> ListByWorkspaceScheduledRangeAsync(
            Guid workspaceId,
            DateTime fromUtc,
            DateTime toUtc,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OrganicPost>>(AllPosts);

        public Task AddAsync(OrganicPost post, CancellationToken cancellationToken = default)
        {
            AllPosts.Add(post);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(OrganicPost post, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<int> CountByWorkspaceAndStatusAsync(
            Guid workspaceId,
            OrganicPostStatus status,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(AllPosts.Count(post => post.WorkspaceId == workspaceId && post.Status == status));

        public Task<IReadOnlyList<OrganicPost>> ListByWorkspaceAndStatusAsync(
            Guid workspaceId,
            OrganicPostStatus status,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OrganicPost>>(
                AllPosts.Where(post => post.WorkspaceId == workspaceId && post.Status == status).ToList());

        public Task<IReadOnlyList<OrganicPostTractionCandidate>> ListPublishedForTractionAsync(
            DateTime publishedSinceUtc,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OrganicPostTractionCandidate>>([]);

        public Task<OrganicPost?> GetByIdeaIdAsync(Guid ideaId, CancellationToken cancellationToken = default) =>
            Task.FromResult(AllPosts.FirstOrDefault(post => post.IdeaId == ideaId));
    }

    private sealed class InMemoryConnectionRepository : IOrganicConnectionRepository
    {
        public List<OrganicConnection> Items { get; } = [];

        public Task<OrganicConnection?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(item => item.Id == id));

        public Task<OrganicConnection?> GetByWorkspacePlatformAndExternalAccountAsync(
            Guid workspaceId,
            OrganicPlatform platform,
            string externalAccountId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(item =>
                item.WorkspaceId == workspaceId && item.Platform == platform && item.ExternalAccountId == externalAccountId));

        public Task<IReadOnlyList<OrganicConnection>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OrganicConnection>>(Items.Where(item => item.WorkspaceId == workspaceId).ToList());

        public Task AddAsync(OrganicConnection connection, CancellationToken cancellationToken = default)
        {
            Items.Add(connection);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(OrganicConnection connection, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<int> CountByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Count(item => item.WorkspaceId == workspaceId));
    }

    private sealed class InMemoryApprovalLinkRepository : IApprovalLinkRepository
    {
        public List<ApprovalLink> AllLinks { get; } = [];

        public Task<ApprovalLink?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
            Task.FromResult(AllLinks.FirstOrDefault(link => link.TokenHash == tokenHash));

        public Task AddAsync(ApprovalLink link, CancellationToken cancellationToken = default)
        {
            AllLinks.Add(link);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(ApprovalLink link, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<int> RevokeActiveByWorkspaceAsync(
            Guid workspaceId,
            DateTime revokedAtUtc,
            CancellationToken cancellationToken = default) => Task.FromResult(0);

        public Task<ApprovalLink?> GetActiveByWorkspaceAsync(
            Guid workspaceId,
            DateTime utcNow,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(AllLinks.FirstOrDefault(link => link.WorkspaceId == workspaceId && link.IsActiveAt(utcNow)));
    }
}
