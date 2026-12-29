using Agents.Application.Abstractions;
using Agents.Application.Dossiers.Queries.GetClientDossier;
using Agents.Domain;
using Agents.Domain.Dossiers;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes da consulta <see cref="GetClientDossierQueryHandler"/>.
/// </summary>
public sealed class GetClientDossierQueryTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");

    /// <summary>
    /// A consulta exige agents.read no workspace informado.
    /// </summary>
    [Fact]
    public void Query_DeveExigirPermissaoAgentsRead()
    {
        var attribute = typeof(GetClientDossierQuery)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Cast<RequireTenantPermissionAttribute>()
            .Single();

        attribute.Permission.Should().Be(TenantPermission.AgentsRead);
        attribute.WorkspaceIdProperty.Should().Be(nameof(GetClientDossierQuery.WorkspaceId));
    }

    /// <summary>
    /// Sem revisão vigente devolve Agents.DossierNotFound.
    /// </summary>
    [Fact]
    public async Task Handle_SemLinha_DeveRetornarDossierNotFound()
    {
        var handler = new GetClientDossierQueryHandler(new InMemoryClientDossierRepository());

        var result = await handler.Handle(new GetClientDossierQuery(WorkspaceId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierNotFound.Code);
    }

    /// <summary>
    /// Com histórico, devolve a revisão vigente de maior versão.
    /// </summary>
    [Fact]
    public async Task Handle_ComHistorico_DeveDevolverAVigente()
    {
        var current = ClientDossier.Create(
            WorkspaceId,
            "https://cliente.example/oferta",
            "Oferta antiga",
            "Agências de médio porte no Brasil",
            5000m,
            [AcquisitionChannel.MetaAds],
            "Brasil",
            "São Paulo",
            null,
            null,
            null).Value;
        var successor = current.Replace(
            "https://cliente.example/nova",
            "Oferta vigente",
            "Agências de médio porte no Brasil",
            8000m,
            [AcquisitionChannel.GoogleAds],
            "Brasil",
            null,
            ["garantido"],
            null,
            null).Value;

        var repository = new InMemoryClientDossierRepository();
        repository.Seed(current, successor);
        var handler = new GetClientDossierQueryHandler(repository);

        var result = await handler.Handle(new GetClientDossierQuery(WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(successor.Id);
        result.Value.Version.Should().Be(2);
        result.Value.Status.Should().Be(DossierStatus.Current);
        result.Value.SiteUrl.Should().Be("https://cliente.example/nova");
        result.Value.Offer.Should().Be("Oferta vigente");
        result.Value.MonthlyMediaBudget.Should().Be(8000m);
        result.Value.Channels.Should().Equal(AcquisitionChannel.GoogleAds);
        result.Value.Market.City.Should().BeNull();
        result.Value.Restrictions.ForbiddenTerms.Should().Equal("garantido");
        result.Value.Restrictions.Competitors.Should().BeEmpty();
    }

    /// <summary>
    /// Workspace vazio não consulta o repositório.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceVazio_DeveFalharSemRepositorio()
    {
        var repository = new InMemoryClientDossierRepository();
        var handler = new GetClientDossierQueryHandler(repository);

        var result = await handler.Handle(new GetClientDossierQuery(Guid.Empty), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        repository.GetCalls.Should().Be(0);
    }

    private sealed class InMemoryClientDossierRepository : IClientDossierRepository
    {
        private readonly List<ClientDossier> _items = [];

        public int GetCalls { get; private set; }

        public void Seed(params ClientDossier[] dossiers) => _items.AddRange(dossiers);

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
        public Task AddAsync(ClientDossier dossier, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        /// <inheritdoc />
        public Task UpdateAsync(ClientDossier dossier, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
