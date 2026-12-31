using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using NSubstitute;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation;
using SocialPublishing.Application.Ideation.Commands.ExecuteSocialIdeation;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Application;

/// <summary>
/// Testes do comando que executa a ideação, aplica o gate e persiste o pacote.
/// </summary>
public sealed class ExecuteSocialIdeationCommandTests
{
    private readonly Guid _workspaceId = Guid.NewGuid();
    private readonly Guid _runId = Guid.NewGuid();
    private readonly Guid _strategyId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
    private readonly InMemoryGenerationRepository _generations = new();
    private readonly InMemoryPackRepository _packs = new();
    private readonly ISocialPublishingUnitOfWork _unitOfWork = Substitute.For<ISocialPublishingUnitOfWork>();
    private readonly ISocialIdeationAgent _agent = Substitute.For<ISocialIdeationAgent>();

    /// <summary>
    /// JSON válido aceito pelo gate persiste o pacote Proposed e devolve packId.
    /// </summary>
    [Fact]
    public async Task Handle_ComPacoteValido_DevePersistirProposed()
    {
        var generation = SeedGeneration();
        _agent.ProposeAsync(Arg.Any<SocialIdeationDossier>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Result<SocialIdeationAgentResult>.Success(new SocialIdeationAgentResult(ValidProposalJson(), 120)));

        var result = await CreateHandler().Handle(
            new ExecuteSocialIdeationCommand(_workspaceId, _runId, generation.Id, SampleDossier()),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PackId.Should().NotBe(Guid.Empty);
        result.Value.LanguageTokens.Should().Be(120);
        _packs.Items.Should().ContainSingle();
        _packs.Items[0].Status.Should().Be(ContentIdeaPackStatus.Proposed);
        _packs.Items[0].Ideas.Should().HaveCount(5);
        generation.PackId.Should().Be(result.Value.PackId);
    }

    /// <summary>
    /// Primeira recusa do gate dispara uma correção; a segunda aceita persiste o pacote.
    /// </summary>
    [Fact]
    public async Task Handle_ComPrimeiraRecusaECorrecaoValida_DevePersistir()
    {
        var generation = SeedGeneration();
        _agent.ProposeAsync(Arg.Any<SocialIdeationDossier>(), null, Arg.Any<CancellationToken>())
            .Returns(Result<SocialIdeationAgentResult>.Success(new SocialIdeationAgentResult("{\"ideas\":[]}", 10)));
        _agent.ProposeAsync(Arg.Any<SocialIdeationDossier>(), Arg.Is<string?>(hint => hint != null), Arg.Any<CancellationToken>())
            .Returns(Result<SocialIdeationAgentResult>.Success(new SocialIdeationAgentResult(ValidProposalJson(), 15)));

        var result = await CreateHandler().Handle(
            new ExecuteSocialIdeationCommand(_workspaceId, _runId, generation.Id, SampleDossier()),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.LanguageTokens.Should().Be(25);
        await _agent.Received(2).ProposeAsync(Arg.Any<SocialIdeationDossier>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Segunda falha do gate devolve IdeaPackInvalid e não persiste pacote.
    /// </summary>
    [Fact]
    public async Task Handle_ComSegundaRecusa_DeveRetornarIdeaPackInvalid()
    {
        var generation = SeedGeneration();
        _agent.ProposeAsync(Arg.Any<SocialIdeationDossier>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Result<SocialIdeationAgentResult>.Success(new SocialIdeationAgentResult("{\"ideas\":[]}", 10)));

        var result = await CreateHandler().Handle(
            new ExecuteSocialIdeationCommand(_workspaceId, _runId, generation.Id, SampleDossier()),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
        _packs.Items.Should().BeEmpty();
    }

    private ExecuteSocialIdeationCommandHandler CreateHandler() =>
        new(_generations, _packs, _agent, _unitOfWork);

    private ContentIdeaPackGeneration SeedGeneration()
    {
        var generation = ContentIdeaPackGeneration.Create(
            _workspaceId,
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            "America/Sao_Paulo",
            5,
            _strategyId).Value;
        generation.BindRun(_runId);
        _generations.Items.Add(generation);
        return generation;
    }

    private SocialIdeationDossier SampleDossier()
    {
        var brand = BrandVoiceProfile.Create(
            _workspaceId,
            "Tom",
            "Persona",
            ["https://example.com"],
            [],
            EmojiPolicy.Allowed,
            20,
            40,
            20,
            25,
            15).Value;

        return new SocialIdeationDossier(
            _workspaceId,
            brand,
            [],
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            "America/Sao_Paulo",
            5,
            [OrganicPlatform.Instagram, OrganicPlatform.FacebookPage, OrganicPlatform.TikTok],
            _strategyId,
            StrategyCitationKeys.FromPlanCounts(1, 1, 1),
            "Oferta",
            "ICP",
            "Posicionamento",
            ["Atrair demanda"],
            ["Capturar lead"],
            ["Converter"],
            "Mensagem de atração",
            "Mensagem de captura",
            "Mensagem de conversão",
            []);
    }

    private string ValidProposalJson()
    {
        var ideas = new[]
        {
            IdeaJson("2026-11-02", "Authority"),
            IdeaJson("2026-11-03", "Authority"),
            IdeaJson("2026-11-04", "Sale"),
            IdeaJson("2026-11-05", "Connection"),
            IdeaJson("2026-11-06", "SocialProof"),
        };
        return "{\"ideas\":[" + string.Join(",", ideas) + "]}";
    }

    private string IdeaJson(string date, string pillar) =>
        $$"""
        {"localDate":"{{date}}","platform":"Instagram","format":"FeedImage","pillar":"{{pillar}}","hook":"Gancho","angle":"Angulo","cta":"CTA","strategyProposalId":"{{_strategyId:D}}","strategyCitation":"plan.d30.0","visualDirection":"Direcao"}
        """;

    private sealed class InMemoryGenerationRepository : IContentIdeaPackGenerationRepository
    {
        public List<ContentIdeaPackGeneration> Items { get; } = [];

        public Task<ContentIdeaPackGeneration?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(item => item.Id == id));

        public Task<ContentIdeaPackGeneration?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(item => item.RunId == runId));

        public Task AddAsync(ContentIdeaPackGeneration generation, CancellationToken cancellationToken = default)
        {
            Items.Add(generation);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(ContentIdeaPackGeneration generation, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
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
}
