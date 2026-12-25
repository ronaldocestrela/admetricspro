using Agents.Application.Abstractions;
using Agents.Application.Handoffs.DTOs;
using Agents.Application.Handoffs.Queries.GetAgentHandoffs;
using Agents.Domain;
using Agents.Domain.Handoffs;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes da consulta <see cref="GetAgentHandoffsQueryHandler"/> (Subfase 5.2).
/// </summary>
public sealed class GetAgentHandoffsQueryTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid OtherWorkspaceId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
    private static readonly DateTime CurrentAtUtc = new(2026, 12, 21, 21, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime OlderStaleAtUtc = new(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime NewerStaleAtUtc = new(2026, 12, 20, 18, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// A consulta exige agents.read no workspace informado.
    /// </summary>
    [Fact]
    public void Query_DeveExigirPermissaoAgentsRead()
    {
        var attribute = typeof(GetAgentHandoffsQuery)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Cast<RequireTenantPermissionAttribute>()
            .Single();

        attribute.Permission.Should().Be(TenantPermission.AgentsRead);
        attribute.WorkspaceIdProperty.Should().Be(nameof(GetAgentHandoffsQuery.WorkspaceId));
    }

    /// <summary>
    /// Workspace vazio não consulta o repositório.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceVazio_DeveFalharSemRepositorio()
    {
        var handoffs = new InMemoryAgentHandoffRepository();
        var handler = new GetAgentHandoffsQueryHandler(handoffs);

        var result = await handler.Handle(new GetAgentHandoffsQuery(Guid.Empty), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        handoffs.ListCalls.Should().Be(0);
    }

    /// <summary>
    /// Sem linhas os cinco destinos da 5.1 ficam bloqueados.
    /// </summary>
    [Fact]
    public async Task Handle_SemHandoffs_DeveBloquearOsCincoDestinos()
    {
        var handoffs = new InMemoryAgentHandoffRepository();
        var handler = new GetAgentHandoffsQueryHandler(handoffs);

        var result = await handler.Handle(new GetAgentHandoffsQuery(WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.WorkspaceId.Should().Be(WorkspaceId);
        result.Value.Eligible.Should().BeEmpty();
        result.Value.Stale.Should().BeEmpty();
        result.Value.Blocked.Select(item => item.DestinationKind).Should().Equal(
            AgentKind.SocialIdeation,
            AgentKind.PaidMeta,
            AgentKind.PaidGoogle,
            AgentKind.PaidTikTok,
            AgentKind.PaidBing);
        result.Value.Blocked.Should().OnlyContain(item =>
            item.State == AgentHandoffUiState.Blocked
            && item.HandoffId == null
            && item.SourceProposalId == null
            && item.SourceKind == null
            && item.Status == null
            && item.CreatedAtUtc == null);
        AssertDtoHasNoPromptFields();
    }

    /// <summary>
    /// Estratégia aprovada com MetaAds deixa SocialIdeation e PaidMeta elegíveis.
    /// </summary>
    [Fact]
    public async Task Handle_ComHandoffsCurrent_DeveClassificarElegiveisEBloqueados()
    {
        var social = OpenCurrent(WorkspaceId, AgentKind.SocialIdeation, CurrentAtUtc);
        var meta = OpenCurrent(WorkspaceId, AgentKind.PaidMeta, CurrentAtUtc);
        var handoffs = new InMemoryAgentHandoffRepository();
        handoffs.Seed(social, meta);
        var handler = new GetAgentHandoffsQueryHandler(handoffs);

        var result = await handler.Handle(new GetAgentHandoffsQuery(WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Eligible.Select(item => item.DestinationKind).Should().Equal(
            AgentKind.SocialIdeation,
            AgentKind.PaidMeta);
        result.Value.Eligible.Should().OnlyContain(item =>
            item.State == AgentHandoffUiState.Eligible
            && item.Status == HandoffStatus.Current
            && item.SourceKind == AgentKind.Strategist);
        result.Value.Eligible[0].HandoffId.Should().Be(social.Id);
        result.Value.Eligible[0].SourceProposalId.Should().Be(social.SourceProposalId);
        result.Value.Eligible[0].CreatedAtUtc.Should().Be(CurrentAtUtc);
        result.Value.Blocked.Select(item => item.DestinationKind).Should().Equal(
            AgentKind.PaidGoogle,
            AgentKind.PaidTikTok,
            AgentKind.PaidBing);
        result.Value.Stale.Should().BeEmpty();
    }

    /// <summary>
    /// Destinos só com linha Stale entram na lista stale, usando a mais recente.
    /// </summary>
    [Fact]
    public async Task Handle_AposSuperseder_DeveListarDestinosStale()
    {
        var older = OpenStale(WorkspaceId, AgentKind.SocialIdeation, OlderStaleAtUtc);
        var newer = OpenStale(WorkspaceId, AgentKind.SocialIdeation, NewerStaleAtUtc);
        var meta = OpenStale(WorkspaceId, AgentKind.PaidMeta, NewerStaleAtUtc);
        var handoffs = new InMemoryAgentHandoffRepository();
        handoffs.Seed(older, newer, meta);
        var handler = new GetAgentHandoffsQueryHandler(handoffs);

        var result = await handler.Handle(new GetAgentHandoffsQuery(WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Eligible.Should().BeEmpty();
        result.Value.Stale.Select(item => item.DestinationKind).Should().Equal(
            AgentKind.SocialIdeation,
            AgentKind.PaidMeta);
        result.Value.Stale[0].HandoffId.Should().Be(newer.Id);
        result.Value.Stale[0].State.Should().Be(AgentHandoffUiState.Stale);
        result.Value.Stale[0].Status.Should().Be(HandoffStatus.Stale);
        result.Value.Stale[0].CreatedAtUtc.Should().Be(NewerStaleAtUtc);
        result.Value.Blocked.Select(item => item.DestinationKind).Should().Equal(
            AgentKind.PaidGoogle,
            AgentKind.PaidTikTok,
            AgentKind.PaidBing);
    }

    /// <summary>
    /// Handoff Current vence o Stale histórico do mesmo destino.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoCurrentEStale_DevePreferirCurrent()
    {
        var stale = OpenStale(WorkspaceId, AgentKind.SocialIdeation, OlderStaleAtUtc);
        var current = OpenCurrent(WorkspaceId, AgentKind.SocialIdeation, CurrentAtUtc);
        var handoffs = new InMemoryAgentHandoffRepository();
        handoffs.Seed(stale, current);
        var handler = new GetAgentHandoffsQueryHandler(handoffs);

        var result = await handler.Handle(new GetAgentHandoffsQuery(WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Eligible.Should().ContainSingle(item => item.DestinationKind == AgentKind.SocialIdeation);
        result.Value.Eligible[0].HandoffId.Should().Be(current.Id);
        result.Value.Stale.Should().NotContain(item => item.DestinationKind == AgentKind.SocialIdeation);
    }

    /// <summary>
    /// Handoff de outro workspace não entra na classificação.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoOutroWorkspace_NaoDeveVazar()
    {
        var other = OpenCurrent(OtherWorkspaceId, AgentKind.SocialIdeation, CurrentAtUtc);
        var handoffs = new InMemoryAgentHandoffRepository();
        handoffs.Seed(other);
        var handler = new GetAgentHandoffsQueryHandler(handoffs);

        var result = await handler.Handle(new GetAgentHandoffsQuery(WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Eligible.Should().BeEmpty();
        result.Value.Blocked.Should().HaveCount(5);
    }

    private static AgentHandoff OpenCurrent(Guid workspaceId, AgentKind destination, DateTime createdAtUtc) =>
        AgentHandoff.Open(workspaceId, Guid.NewGuid(), AgentKind.Strategist, destination, createdAtUtc).Value;

    private static AgentHandoff OpenStale(Guid workspaceId, AgentKind destination, DateTime createdAtUtc)
    {
        var handoff = OpenCurrent(workspaceId, destination, createdAtUtc);
        handoff.MarkStale().IsSuccess.Should().BeTrue();
        return handoff;
    }

    private static void AssertDtoHasNoPromptFields()
    {
        var names = typeof(AgentHandoffsDto).GetProperties().Select(property => property.Name)
            .Concat(typeof(AgentHandoffDestinationDto).GetProperties().Select(property => property.Name))
            .ToArray();
        names.Should().NotContain(["Prompt", "RawResponse", "ModelResponse", "PayloadJson"]);
    }

    private sealed class InMemoryAgentHandoffRepository : IAgentHandoffRepository
    {
        private readonly List<AgentHandoff> _items = [];

        public int ListCalls { get; private set; }

        public void Seed(params AgentHandoff[] handoffs) => _items.AddRange(handoffs);

        public Task<AgentHandoff?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.FirstOrDefault(handoff => handoff.Id == id));
        }

        public Task<AgentHandoff?> GetCurrentByWorkspaceAndDestinationAsync(
            Guid workspaceId,
            AgentKind destinationKind,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.FirstOrDefault(handoff =>
                handoff.WorkspaceId == workspaceId
                && handoff.DestinationKind == destinationKind
                && handoff.Status == HandoffStatus.Current));
        }

        public Task<IReadOnlyList<AgentHandoff>> ListCurrentByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AgentHandoff> current = _items
                .Where(handoff => handoff.WorkspaceId == workspaceId && handoff.Status == HandoffStatus.Current)
                .ToList();
            return Task.FromResult(current);
        }

        public Task<IReadOnlyList<AgentHandoff>> ListByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default)
        {
            ListCalls++;
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AgentHandoff> listed = _items
                .Where(handoff => handoff.WorkspaceId == workspaceId)
                .ToList();
            return Task.FromResult(listed);
        }

        public Task AddAsync(AgentHandoff handoff, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _items.Add(handoff);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(AgentHandoff handoff, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }
}
