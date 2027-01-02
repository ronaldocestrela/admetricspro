using FluentAssertions;
using NSubstitute;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation.Commands.AcceptIdeaPackGeneration;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Ideation;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Application;

/// <summary>
/// Testes do aceite do pedido de geração do pacote de ideias.
/// </summary>
public sealed class AcceptIdeaPackGenerationCommandTests
{
    private readonly Guid _workspaceId = Guid.NewGuid();
    private readonly FakeBrandVoiceRepository _brandVoices = new();
    private readonly InMemoryGenerationRepository _generations = new();
    private readonly ISocialPublishingUnitOfWork _unitOfWork = Substitute.For<ISocialPublishingUnitOfWork>();

    /// <summary>
    /// Sem Brand Voice o pedido falha.
    /// </summary>
    [Fact]
    public async Task Handle_SemBrandVoice_DeveRetornarBrandVoiceNotFound()
    {
        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.BrandVoiceNotFound.Code);
    }

    /// <summary>
    /// Sem estratégia vigente o pedido falha com StrategyRequired.
    /// </summary>
    [Fact]
    public async Task Handle_SemEstrategia_DeveRetornarStrategyRequired()
    {
        SeedBrandVoice();
        var command = ValidCommand() with { StrategyProposalId = Guid.Empty };

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.StrategyRequired.Code);
    }

    /// <summary>
    /// Pedido válido persiste a geração e devolve o identificador.
    /// </summary>
    [Fact]
    public async Task Handle_ComPedidoValido_DevePersistirGeracao()
    {
        SeedBrandVoice();

        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.GenerationId.Should().NotBe(Guid.Empty);
        _generations.Items.Should().ContainSingle();
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    private AcceptIdeaPackGenerationCommandHandler CreateHandler() =>
        new(_brandVoices, _generations, _unitOfWork);

    private AcceptIdeaPackGenerationCommand ValidCommand() =>
        new(
            _workspaceId,
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            "America/Sao_Paulo",
            5,
            Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"));

    private void SeedBrandVoice()
    {
        var profile = BrandVoiceProfile.Create(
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
        _brandVoices.Items.Add(profile);
    }

    private sealed class FakeBrandVoiceRepository : IBrandVoiceRepository
    {
        public List<BrandVoiceProfile> Items { get; } = [];

        public Task<BrandVoiceProfile?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(item => item.Id == id));

        public Task<BrandVoiceProfile?> GetByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(item => item.WorkspaceId == workspaceId));

        public Task<IReadOnlyList<BrandVoiceProfile>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<BrandVoiceProfile>>(Items.Where(item => item.WorkspaceId == workspaceId).ToList());

        public Task AddAsync(BrandVoiceProfile profile, CancellationToken cancellationToken = default)
        {
            Items.Add(profile);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(BrandVoiceProfile profile, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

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
}
