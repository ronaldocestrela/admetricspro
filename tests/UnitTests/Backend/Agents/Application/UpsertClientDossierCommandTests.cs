using Agents.Application.Abstractions;
using Agents.Application.Dossiers.Commands.UpsertClientDossier;
using Agents.Domain;
using Agents.Domain.Dossiers;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes do comando <see cref="UpsertClientDossierCommandHandler"/>.
/// </summary>
public sealed class UpsertClientDossierCommandTests
{
    private readonly Guid _workspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private readonly InMemoryClientDossierRepository _repository = new();
    private readonly IAgentsUnitOfWork _unitOfWork = Substitute.For<IAgentsUnitOfWork>();

    /// <summary>
    /// O comando exige agents.dossier.write no workspace informado.
    /// </summary>
    [Fact]
    public void Command_DeveExigirPermissaoAgentsDossierWrite()
    {
        var attribute = typeof(UpsertClientDossierCommand)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Cast<RequireTenantPermissionAttribute>()
            .Single();

        attribute.Permission.Should().Be(TenantPermission.AgentsDossierWrite);
        attribute.WorkspaceIdProperty.Should().Be(nameof(UpsertClientDossierCommand.WorkspaceId));
    }

    /// <summary>
    /// Workspace vazio falha sem consultar o repositório nem commitar.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceVazio_DeveFalharSemRepositorioNemCommit()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand() with { WorkspaceId = Guid.Empty }, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        _repository.GetCalls.Should().Be(0);
        _repository.AddCalls.Should().Be(0);
        _repository.UpdateCalls.Should().Be(0);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// A primeira gravação persiste a versão 1 vigente e commita uma vez.
    /// </summary>
    [Fact]
    public async Task Handle_PrimeiraChamada_DevePersistirVersao1Vigente()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.WorkspaceId.Should().Be(_workspaceId);
        result.Value.Version.Should().Be(1);
        result.Value.Status.Should().Be(DossierStatus.Current);
        result.Value.SiteUrl.Should().Be("https://cliente.example/oferta");
        result.Value.Offer.Should().Be("Consultoria de tráfego pago");
        result.Value.Icp.Should().Be("Agências de médio porte no Brasil");
        result.Value.MonthlyMediaBudget.Should().Be(5000m);
        result.Value.Channels.Should().Equal(AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds);
        result.Value.Market.Country.Should().Be("Brasil");
        result.Value.Market.City.Should().Be("São Paulo");
        result.Value.Restrictions.ForbiddenTerms.Should().Equal("garantido");
        result.Value.Restrictions.Competitors.Should().Equal("Concorrente A");
        result.Value.Restrictions.DisallowedClaims.Should().Equal("resultado em 7 dias");
        result.Value.DestinationHostAllowlist.Should().BeEmpty();

        _repository.GetCalls.Should().Be(1);
        _repository.AddCalls.Should().Be(1);
        _repository.UpdateCalls.Should().Be(0);
        _repository.All.Should().ContainSingle();
        _repository.All[0].Status.Should().Be(DossierStatus.Current);
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// A segunda gravação deixa só a nova revisão vigente e conserva a anterior substituída.
    /// </summary>
    [Fact]
    public async Task Handle_SegundaChamada_DeveDeixarSomenteANovaVigente()
    {
        var handler = CreateHandler();
        var first = await handler.Handle(ValidCommand(), CancellationToken.None);
        first.IsSuccess.Should().BeTrue();

        var result = await handler.Handle(
            ValidCommand() with { Offer = "Oferta revisada", MonthlyMediaBudget = 8000m },
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().NotBe(first.Value.Id);
        result.Value.Version.Should().Be(2);
        result.Value.Status.Should().Be(DossierStatus.Current);
        result.Value.Offer.Should().Be("Oferta revisada");
        result.Value.MonthlyMediaBudget.Should().Be(8000m);

        var current = _repository.All.Where(dossier => dossier.Status == DossierStatus.Current).ToList();
        current.Should().ContainSingle();
        current[0].Id.Should().Be(result.Value.Id);
        current[0].Version.Should().Be(2);

        var superseded = _repository.All.Single(dossier => dossier.Status == DossierStatus.Superseded);
        superseded.Id.Should().Be(first.Value.Id);
        superseded.Version.Should().Be(1);
        superseded.Offer.Should().Be("Consultoria de tráfego pago");

        _repository.AddCalls.Should().Be(2);
        _repository.UpdateCalls.Should().Be(1);
        await _unitOfWork.Received(2).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// URL http, orçamento negativo ou canal fora do enum falham sem commit e sem alterar a vigente.
    /// </summary>
    [Theory]
    [InlineData("http://cliente.example/oferta", 10, false)]
    [InlineData("https://cliente.example/oferta", -1, false)]
    [InlineData("https://cliente.example/oferta", 10, true)]
    public async Task Handle_QuandoContratoInvalido_DeveFalharSemCommit(string siteUrl, int budget, bool unknownChannel)
    {
        var handler = CreateHandler();
        var seeded = await handler.Handle(ValidCommand(), CancellationToken.None);
        seeded.IsSuccess.Should().BeTrue();
        _unitOfWork.ClearReceivedCalls();

        var channels = unknownChannel
            ? new List<AcquisitionChannel> { (AcquisitionChannel)99 }
            : new List<AcquisitionChannel> { AcquisitionChannel.MetaAds };

        var result = await handler.Handle(
            ValidCommand() with
            {
                SiteUrl = siteUrl,
                MonthlyMediaBudget = budget,
                Channels = channels
            },
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        _repository.All.Should().ContainSingle();
        _repository.All[0].Status.Should().Be(DossierStatus.Current);
        _repository.All[0].Version.Should().Be(1);
        _repository.All[0].Offer.Should().Be("Consultoria de tráfego pago");
        _repository.AddCalls.Should().Be(1);
        _repository.UpdateCalls.Should().Be(0);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Allowlist curta persiste hosts normalizados na revisão vigente.
    /// </summary>
    [Fact]
    public async Task Handle_ComAllowlist_DevePersistirHostsNormalizados()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            ValidCommand() with { DestinationHostAllowlist = ["  LP.Cliente.Example  "] },
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.DestinationHostAllowlist.Should().Equal("lp.cliente.example");
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Host com esquema ou caminho falha o contrato e não commita.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoAllowlistInvalida_DeveFalharSemCommit()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            ValidCommand() with { DestinationHostAllowlist = ["https://lp.cliente.example"] },
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    private UpsertClientDossierCommandHandler CreateHandler() => new(_repository, _unitOfWork);

    private UpsertClientDossierCommand ValidCommand() =>
        new(
            _workspaceId,
            "https://cliente.example/oferta",
            "Consultoria de tráfego pago",
            "Agências de médio porte no Brasil",
            5000m,
            [AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds],
            "Brasil",
            "São Paulo",
            ["garantido"],
            ["Concorrente A"],
            ["resultado em 7 dias"]);

    private sealed class InMemoryClientDossierRepository : IClientDossierRepository
    {
        private readonly List<ClientDossier> _items = [];

        public int GetCalls { get; private set; }

        public int AddCalls { get; private set; }

        public int UpdateCalls { get; private set; }

        public IReadOnlyList<ClientDossier> All => _items;

        /// <inheritdoc />
        public Task<ClientDossier?> GetCurrentByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default)
        {
            GetCalls++;
            cancellationToken.ThrowIfCancellationRequested();
            ClientDossier? current = null;
            foreach (var item in _items)
            {
                if (item.WorkspaceId != workspaceId || item.Status != DossierStatus.Current)
                {
                    continue;
                }

                if (current is null || item.Version > current.Version)
                {
                    current = item;
                }
            }

            return Task.FromResult(current);
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<ClientDossier>> ListCurrentAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<ClientDossier> current = _items
                .Where(item => item.Status == DossierStatus.Current)
                .ToList();
            return Task.FromResult(current);
        }

        /// <inheritdoc />
        public Task AddAsync(ClientDossier dossier, CancellationToken cancellationToken = default)
        {
            AddCalls++;
            cancellationToken.ThrowIfCancellationRequested();
            _items.Add(dossier);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task UpdateAsync(ClientDossier dossier, CancellationToken cancellationToken = default)
        {
            UpdateCalls++;
            cancellationToken.ThrowIfCancellationRequested();
            var index = _items.FindIndex(item => item.Id == dossier.Id);
            if (index < 0)
            {
                _items.Add(dossier);
            }
            else if (!ReferenceEquals(_items[index], dossier))
            {
                _items[index] = dossier;
            }

            return Task.CompletedTask;
        }
    }
}
