using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Infrastructure.MultiTenancy;
using FluentAssertions;
using NSubstitute;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Traction;
using SocialPublishing.Application.Planning;
using SocialPublishing.Application.Planning.Agent;
using SocialPublishing.Application.Planning.Commands.GenerateEditorialPlan;
using SocialPublishing.Application.Planning.Commands.GenerateSlotCopy;
using SocialPublishing.Application.Planning.Copy;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Planning;
using SocialPublishing.Domain.Posts;
using Xunit;
using BuildingBlocks.Application.Messaging;

namespace UnitTests.Backend.SocialPublishing.Application;

/// <summary>
/// Testes do comando <see cref="GenerateEditorialPlanCommandHandler"/> (Subfase 3.4).
/// </summary>
public sealed class GenerateEditorialPlanCommandTests
{
    private const string SaoPaulo = "America/Sao_Paulo";

    private readonly Guid _workspaceId = Guid.NewGuid();
    private readonly FakeBrandVoiceRepository _brandVoiceRepository = new();
    private readonly FakeConnectionRepository _connectionRepository = new();
    private readonly InMemoryPostRepository _postRepository = new();
    private readonly InMemoryPlanGenerationRepository _planRepository = new();
    private readonly ISocialPublishingUnitOfWork _unitOfWork = Substitute.For<ISocialPublishingUnitOfWork>();
    private readonly SequentialCreativeGenerator _generator = new();

    /// <summary>
    /// Plano válido cria posts Draft com metadados do slot e legenda composta.
    /// </summary>
    [Fact]
    public async Task Handle_ComPlanoValido_DeveCriarPostsDraftComCopia()
    {
        SeedBrandVoice();
        SeedAllPlatformConnections();
        _generator.SetDefaultSuccess("Legenda base", ["marca"], ["nicho"], ["alcance"]);

        var command = DefaultCommand();
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.CreatedPostIds.Should().HaveCount(5);
        result.Value.FailedSlots.Should().BeEmpty();

        var posts = _postRepository.AllPosts;
        posts.Should().HaveCount(5);
        posts.Should().OnlyContain(p => p.Status == OrganicPostStatus.Draft);
        posts.Should().OnlyContain(p => p.WorkspaceId == _workspaceId);
        posts[0].Caption.Should().Contain("Legenda base");
        posts[0].Caption.Should().Contain("#marca");
        posts[0].ScheduledAtUtc.Should().Be(new DateTime(2026, 11, 2, 13, 0, 0, DateTimeKind.Utc));
    }

    /// <summary>
    /// Falha de cópia em um slot preserva posts anteriores e registra failedSlots.
    /// </summary>
    [Fact]
    public async Task Handle_ComFalhaDeCopiaNoMeio_DevePreservarPostsAnteriores()
    {
        SeedBrandVoice();
        SeedAllPlatformConnections();
        _generator.SetDefaultSuccess("Ok", ["a"], [], []);
        _generator.FailOnCall(3, SocialErrors.CopyGenerationFailed);

        var result = await CreateHandler().Handle(DefaultCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.CreatedPostIds.Should().HaveCount(4);
        result.Value.FailedSlots.Should().ContainSingle();
        result.Value.FailedSlots[0].ErrorCode.Should().Be(SocialErrors.CopyGenerationFailed.Code);
        _postRepository.AllPosts.Should().HaveCount(4);
        await _unitOfWork.Received(7).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Falha total de configuração com mesma chave reabre o plano e chama o gerador novamente.
    /// </summary>
    [Fact]
    public async Task Handle_AposFalhaTotalDeConfigComMesmaChave_DeveChamarGeradorNovamente()
    {
        SeedBrandVoice();
        SeedAllPlatformConnections();
        _generator.FailAll(SocialErrors.AiConfigurationMissing);

        var handler = CreateHandler();
        var command = DefaultCommand();

        var first = await handler.Handle(command, CancellationToken.None);
        first.IsSuccess.Should().BeTrue();
        first.Value.CreatedPostIds.Should().BeEmpty();
        first.Value.FailedSlots.Should().NotBeEmpty();
        var callsAfterFirst = _generator.CallCount;
        callsAfterFirst.Should().Be(5);

        _generator.ClearFailAll();
        _generator.SetDefaultSuccess("Legenda nova", ["marca"], [], []);

        var second = await handler.Handle(command, CancellationToken.None);

        second.IsSuccess.Should().BeTrue();
        second.Value.CreatedPostIds.Should().HaveCount(5);
        _generator.CallCount.Should().Be(callsAfterFirst + 5);
        _postRepository.AllPosts.Should().HaveCount(5);
    }

    /// <summary>
    /// Nova geração com mesma chave reprocessa apenas slots falhos sem duplicar rascunhos.
    /// </summary>
    [Fact]
    public async Task Handle_ComFalhaParcialERetry_DeveMaterializarSomenteSlotFalho()
    {
        SeedBrandVoice();
        SeedAllPlatformConnections();
        _generator.SetDefaultSuccess("Ok", ["a"], [], []);
        _generator.FailOnCall(3, SocialErrors.CopyGenerationFailed);

        var handler = CreateHandler();
        var command = DefaultCommand();

        var first = await handler.Handle(command, CancellationToken.None);
        first.Value.CreatedPostIds.Should().HaveCount(4);
        first.Value.FailedSlots.Should().ContainSingle();
        var callsAfterFirst = _generator.CallCount;

        var second = await handler.Handle(command, CancellationToken.None);

        second.IsSuccess.Should().BeTrue();
        second.Value.CreatedPostIds.Should().HaveCount(5);
        second.Value.FailedSlots.Should().BeEmpty();
        _generator.CallCount.Should().Be(callsAfterFirst + 1);
        _postRepository.AllPosts.Should().HaveCount(5);
    }

    /// <summary>
    /// Reexecução com mesma chave não duplica posts nem chama o gerador.
    /// </summary>
    [Fact]
    public async Task Handle_ComMesmaChaveIdempotente_NaoDuplicaPosts()
    {
        SeedBrandVoice();
        SeedAllPlatformConnections();
        _generator.SetDefaultSuccess("Legenda", ["tag"], [], []);

        var handler = CreateHandler();
        var command = DefaultCommand();

        var first = await handler.Handle(command, CancellationToken.None);
        var callsAfterFirst = _generator.CallCount;

        var second = await handler.Handle(command, CancellationToken.None);

        second.IsSuccess.Should().BeTrue();
        second.Value.CreatedPostIds.Should().BeEquivalentTo(first.Value.CreatedPostIds);
        second.Value.FailedSlots.Should().BeEquivalentTo(first.Value.FailedSlots);
        _generator.CallCount.Should().Be(callsAfterFirst);
        _postRepository.AllPosts.Should().HaveCount(5);
    }

    /// <summary>
    /// Com agente habilitado e proposta aceita, persiste origem Agent e justificativa.
    /// </summary>
    [Fact]
    public async Task Handle_ComAgenteAceito_DevePersistirOrigemAgent()
    {
        SeedBrandVoice();
        SeedAllPlatformConnections();
        _generator.SetDefaultSuccess("Legenda agente", ["a"], [], []);

        var profile = (await _brandVoiceRepository.GetByWorkspaceAsync(_workspaceId, CancellationToken.None))!;
        var plannerSlots = EditorialCalendarPlanner.Plan(
            profile,
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            SaoPaulo,
            5,
            0).Value;

        var proposal = new EditorialPlanProposal(
            plannerSlots.Select(s => new EditorialPlanProposalSlot(s.LocalDate, s.Pillar, s.Platform, s.Format)).ToList());

        var handler = CreateHandler(
            new EnabledPlanningAgentPolicy(),
            new StubPlanningAgent(proposal, "Justificativa estratégica"));

        var result = await handler.Handle(DefaultCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PlanningSource.Should().Be(EditorialPlanningSource.Agent);
        result.Value.PlanningRationale.Should().Be("Justificativa estratégica");
    }

    /// <summary>
    /// Proposta rejeitada pelo gate deve usar planner determinístico.
    /// </summary>
    [Fact]
    public async Task Handle_ComPropostaRejeitada_DeveUsarPlannerDeterministico()
    {
        SeedBrandVoice();
        SeedAllPlatformConnections();
        _generator.SetDefaultSuccess("Legenda", ["a"], [], []);

        var invalidSlots = new List<EditorialPlanProposalSlot>();
        for (var i = 0; i < 5; i++)
        {
            invalidSlots.Add(new EditorialPlanProposalSlot(
                new DateOnly(2026, 11, 2).AddDays(i),
                ContentPillar.Authority,
                OrganicPlatform.Instagram,
                OrganicPostFormat.FeedImage));
        }

        var handler = CreateHandler(
            new EnabledPlanningAgentPolicy(),
            new StubPlanningAgent(new EditorialPlanProposal(invalidSlots), "Inválida"));

        var result = await handler.Handle(DefaultCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PlanningSource.Should().Be(EditorialPlanningSource.Deterministic);
        result.Value.PlanningRationale.Should().BeNull();
    }

    /// <summary>
    /// Flag desligada não deve invocar o agente.
    /// </summary>
    [Fact]
    public async Task Handle_ComFlagDesligada_NaoChamaAgente()
    {
        SeedBrandVoice();
        SeedAllPlatformConnections();
        _generator.SetDefaultSuccess("Legenda", ["a"], [], []);

        var agent = new StubPlanningAgent(new EditorialPlanProposal([]), "Não deve rodar");
        var handler = CreateHandler(new DisabledEditorialPlanningAgentPolicy(), agent);

        var result = await handler.Handle(DefaultCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        agent.CallCount.Should().Be(0);
        result.Value.PlanningSource.Should().Be(EditorialPlanningSource.Deterministic);
    }

    /// <summary>
    /// Brand Voice ausente falha antes de qualquer commit.
    /// </summary>
    [Fact]
    public async Task Handle_SemBrandVoice_NaoCommita()
    {
        var result = await CreateHandler().Handle(DefaultCommand(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.BrandVoiceNotFound.Code);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Intervalo inválido falha sem commit.
    /// </summary>
    [Fact]
    public async Task Handle_ComIntervaloInvalido_NaoCommita()
    {
        SeedBrandVoice();
        var command = DefaultCommand() with { RangeStart = new DateOnly(2026, 11, 10), RangeEnd = new DateOnly(2026, 11, 1) };

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.PlanRangeInvalid.Code);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Posts por semana inválidos falham sem commit.
    /// </summary>
    [Fact]
    public async Task Handle_ComPostsPorSemanaInvalido_NaoCommita()
    {
        SeedBrandVoice();
        var command = DefaultCommand() with { PostsPerWeek = 0 };

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.PostsPerWeekInvalid.Code);
        await _unitOfWork.DidNotReceive().CommitAsync(CancellationToken.None);
    }

    /// <summary>
    /// Sem conexão ativa a cópia ainda é pedida à LLM e o rascunho nasce sem vínculo de conta.
    /// </summary>
    [Fact]
    public async Task Handle_SemConexaoParaRede_DeveGerarCopiaECriarRascunho()
    {
        SeedBrandVoice();
        _generator.SetDefaultSuccess("Legenda sem conta", ["a"], [], []);

        var result = await CreateHandler().Handle(DefaultCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.FailedSlots.Should().BeEmpty();
        result.Value.CreatedPostIds.Should().HaveCount(5);
        _generator.CallCount.Should().Be(5);
        _postRepository.AllPosts.Should().OnlyContain(p => p.ConnectionId == Guid.Empty);
        _postRepository.AllPosts.Should().OnlyContain(p => p.Caption.Contains("Legenda sem conta"));
    }

    /// <summary>
    /// Plano concluído só com ConnectionRequired e zero posts é reaberto e chama a LLM.
    /// </summary>
    [Fact]
    public async Task Handle_AposFalhaTotalDeConexao_DeveChamarGeradorNovamente()
    {
        SeedBrandVoice();
        _generator.SetDefaultSuccess("Legenda reaberta", ["a"], [], []);
        var command = DefaultCommand();
        var frozen = EditorialPlanGeneration.Start(command.WorkspaceId, command.RangeStart, command.RangeEnd, command.Seed).Value;
        frozen.RecordFailedSlot(new EditorialPlanFailedSlot(
            command.RangeStart,
            new DateTime(2026, 11, 2, 13, 0, 0, DateTimeKind.Utc),
            ContentPillar.Authority,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            SocialErrors.ConnectionRequired.Code,
            SocialErrors.ConnectionRequired.Description));
        frozen.Complete();
        _planRepository.Seed(frozen);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.CreatedPostIds.Should().HaveCount(5);
        _generator.CallCount.Should().Be(5);
    }

    private GenerateEditorialPlanCommand DefaultCommand() =>
        new(
            _workspaceId,
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            SaoPaulo,
            PostsPerWeek: 5,
            Seed: 0);

    private GenerateEditorialPlanCommandHandler CreateHandler(
        IEditorialPlanningAgentPolicy? policy = null,
        IEditorialPlanningAgent? agent = null)
    {
        var tenantAccessor = new TenantContextAccessor();
        tenantAccessor.TenantContext = TenantContext.Create(
            Guid.NewGuid(),
            "slug",
            TenantResolutionSource.Header);

        var slotCopyHandler = new GenerateSlotCopyCommandHandler(
            _brandVoiceRepository,
            _generator,
            tenantAccessor);

        var sender = Substitute.For<ICommandBus>();
        sender.SendAsync(Arg.Any<GenerateSlotCopyCommand>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => slotCopyHandler.Handle(
                callInfo.Arg<GenerateSlotCopyCommand>(),
                callInfo.Arg<CancellationToken>()));

        var slotsResolver = new EditorialPlanSlotsResolver(
            policy ?? new DisabledEditorialPlanningAgentPolicy(),
            agent ?? new StubPlanningAgent(new EditorialPlanProposal([]), string.Empty),
            new EditorialPlanningDossierBuilder(_postRepository));

        return new GenerateEditorialPlanCommandHandler(
            _brandVoiceRepository,
            _connectionRepository,
            _postRepository,
            _planRepository,
            _unitOfWork,
            sender,
            tenantAccessor,
            slotsResolver);
    }

    private void SeedBrandVoice() =>
        _brandVoiceRepository.Seed(
            BrandVoiceProfile.Create(
                _workspaceId,
                "Tom",
                "Persona",
                ["https://example.com"],
                [],
                EmojiPolicy.Sparingly,
                15,
                40,
                20,
                25,
                15).Value);

    private void SeedAllPlatformConnections() =>
        _connectionRepository.Seed(
            CreateConnection(OrganicPlatform.Instagram),
            CreateConnection(OrganicPlatform.FacebookPage),
            CreateConnection(OrganicPlatform.TikTok));

    private OrganicConnection CreateConnection(OrganicPlatform platform) =>
        OrganicConnection.Create(
            _workspaceId,
            platform,
            $"{platform}-ext",
            $"{platform} display",
            "scope",
            "cipher").Value;

    private sealed class FakeBrandVoiceRepository : IBrandVoiceRepository
    {
        private BrandVoiceProfile? _profile;

        public void Seed(BrandVoiceProfile profile) => _profile = profile;

        public Task<BrandVoiceProfile?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_profile?.Id == id ? _profile : null);

        public Task<BrandVoiceProfile?> GetByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_profile?.WorkspaceId == workspaceId ? _profile : null);

        public Task<IReadOnlyList<BrandVoiceProfile>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<BrandVoiceProfile>>(
                _profile?.WorkspaceId == workspaceId ? [_profile] : Array.Empty<BrandVoiceProfile>());

        public Task AddAsync(BrandVoiceProfile profile, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task UpdateAsync(BrandVoiceProfile profile, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeConnectionRepository : IOrganicConnectionRepository
    {
        private readonly List<OrganicConnection> _connections = new();

        public void Seed(params OrganicConnection[] connections) => _connections.AddRange(connections);

        public Task<OrganicConnection?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_connections.FirstOrDefault(c => c.Id == id));

        public Task<OrganicConnection?> GetByWorkspacePlatformAndExternalAccountAsync(
            Guid workspaceId,
            OrganicPlatform platform,
            string externalAccountId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_connections.FirstOrDefault(c =>
                c.WorkspaceId == workspaceId &&
                c.Platform == platform &&
                c.ExternalAccountId == externalAccountId));

        public Task<IReadOnlyList<OrganicConnection>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OrganicConnection>>(_connections.Where(c => c.WorkspaceId == workspaceId).ToList());

        public Task AddAsync(OrganicConnection connection, CancellationToken cancellationToken = default)
        {
            _connections.Add(connection);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(OrganicConnection connection, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<int> CountByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_connections.Count(c => c.WorkspaceId == workspaceId));
    }

    private sealed class InMemoryPostRepository : IOrganicPostRepository
    {
        public List<OrganicPost> AllPosts { get; } = new();

        public Task<OrganicPost?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(AllPosts.FirstOrDefault(p => p.Id == id));

        public Task<IReadOnlyList<OrganicPost>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OrganicPost>>(AllPosts.Where(p => p.WorkspaceId == workspaceId).ToList());

        public Task<IReadOnlyList<OrganicPost>> ListByWorkspaceScheduledRangeAsync(
            Guid workspaceId,
            DateTime fromUtc,
            DateTime toUtc,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OrganicPost>>(
                AllPosts
                    .Where(p => p.WorkspaceId == workspaceId &&
                                p.ScheduledAtUtc >= fromUtc &&
                                p.ScheduledAtUtc <= toUtc)
                    .OrderBy(p => p.ScheduledAtUtc)
                    .ToList());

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
            Task.FromResult(AllPosts.Count(p => p.WorkspaceId == workspaceId && p.Status == status));

        public Task<IReadOnlyList<OrganicPost>> ListByWorkspaceAndStatusAsync(
            Guid workspaceId,
            OrganicPostStatus status,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OrganicPost>>(
                AllPosts.Where(p => p.WorkspaceId == workspaceId && p.Status == status).ToList());

        public Task<IReadOnlyList<OrganicPostTractionCandidate>> ListPublishedForTractionAsync(
            DateTime publishedSinceUtc,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OrganicPostTractionCandidate>>(Array.Empty<OrganicPostTractionCandidate>());
    }

    private sealed class InMemoryPlanGenerationRepository : IEditorialPlanGenerationRepository
    {
        private readonly List<EditorialPlanGeneration> _items = new();

        public Task<EditorialPlanGeneration?> GetByKeyAsync(
            Guid workspaceId,
            DateOnly rangeStart,
            DateOnly rangeEnd,
            int seed,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(g =>
                g.WorkspaceId == workspaceId &&
                g.RangeStart == rangeStart &&
                g.RangeEnd == rangeEnd &&
                g.Seed == seed));

        public void Seed(EditorialPlanGeneration generation) => _items.Add(generation);

        public Task AddAsync(EditorialPlanGeneration generation, CancellationToken cancellationToken = default)
        {
            _items.Add(generation);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(EditorialPlanGeneration generation, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class EnabledPlanningAgentPolicy : IEditorialPlanningAgentPolicy
    {
        public Task<bool> IsAgentEnabledAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class StubPlanningAgent : IEditorialPlanningAgent
    {
        private readonly EditorialPlanProposal _proposal;
        private readonly string _rationale;

        public StubPlanningAgent(EditorialPlanProposal proposal, string rationale)
        {
            _proposal = proposal;
            _rationale = rationale;
        }

        public int CallCount { get; private set; }

        public Task<Result<EditorialPlanningAgentResult>> ProposeAsync(
            EditorialPlanningDossier dossier,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(Result<EditorialPlanningAgentResult>.Success(
                new EditorialPlanningAgentResult(_proposal, _rationale)));
        }
    }

    private sealed class SequentialCreativeGenerator : ISocialCreativeGenerator
    {
        private readonly List<(int CallIndex, Error Error)> _failures = new();
        private Error? _failAllWith;
        private string _caption = "Legenda";
        private IReadOnlyList<string> _brand = ["marca"];
        private IReadOnlyList<string> _niche = [];
        private IReadOnlyList<string> _reach = [];

        public int CallCount { get; private set; }

        public void FailAll(Error error) => _failAllWith = error;

        public void ClearFailAll() => _failAllWith = null;

        public void SetDefaultSuccess(string caption, IReadOnlyList<string> brand, IReadOnlyList<string> niche, IReadOnlyList<string> reach)
        {
            _caption = caption;
            _brand = brand;
            _niche = niche;
            _reach = reach;
        }

        public void FailOnCall(int callIndex, Error error) => _failures.Add((callIndex, error));

        public Task<Result<GeneratedCopyDraft>> GenerateAsync(CopyBrief brief, CancellationToken cancellationToken = default)
        {
            CallCount++;
            if (_failAllWith is not null)
            {
                return Task.FromResult(Result<GeneratedCopyDraft>.Failure(_failAllWith));
            }

            if (_failures.Any(f => f.CallIndex == CallCount))
            {
                var error = _failures.First(f => f.CallIndex == CallCount).Error;
                return Task.FromResult(Result<GeneratedCopyDraft>.Failure(error));
            }

            return Task.FromResult(Result<GeneratedCopyDraft>.Success(
                new GeneratedCopyDraft(_caption, _brand, _niche, _reach)));
        }
    }
}
