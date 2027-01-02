using Agents.Application.Abstractions;
using Agents.Application.Paid.Commands.UpsertPaidAutonomyPolicy;
using Agents.Application.Paid.Queries.GetPaidAutonomyPolicy;
using Agents.Domain;
using Agents.Domain.Paid;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes da leitura e da gravação da política de autonomia paga.
/// </summary>
public sealed class PaidAutonomyPolicyCommandTests
{
    private readonly Guid _workspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private readonly InMemoryPaidAutonomyPolicyRepository _policies = new();
    private readonly IAgentsUnitOfWork _unitOfWork = Substitute.For<IAgentsUnitOfWork>();

    /// <summary>
    /// A leitura exige agents.read.
    /// </summary>
    [Fact]
    public void Query_DeveExigirPermissaoAgentsRead()
    {
        var attribute = typeof(GetPaidAutonomyPolicyQuery)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Cast<RequireTenantPermissionAttribute>()
            .Single();

        attribute.Permission.Should().Be(TenantPermission.AgentsRead);
        attribute.WorkspaceIdProperty.Should().Be(nameof(GetPaidAutonomyPolicyQuery.WorkspaceId));
    }

    /// <summary>
    /// A gravação exige agents.paid.policy.write, não agents.proposal.decide.
    /// </summary>
    [Fact]
    public void Command_DeveExigirPermissaoAgentsPaidPolicyWrite()
    {
        var attribute = typeof(UpsertPaidAutonomyPolicyCommand)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Cast<RequireTenantPermissionAttribute>()
            .Single();

        attribute.Permission.Should().Be(TenantPermission.AgentsPaidPolicyWrite);
        attribute.WorkspaceIdProperty.Should().Be(nameof(UpsertPaidAutonomyPolicyCommand.WorkspaceId));
    }

    /// <summary>
    /// Sem linha gravada a leitura devolve RecommendOnly e piso 50.
    /// </summary>
    [Fact]
    public async Task Get_SemLinha_DeveRetornarPadraoRecommendOnly()
    {
        var handler = new GetPaidAutonomyPolicyQueryHandler(_policies);

        var result = await handler.Handle(new GetPaidAutonomyPolicyQuery(_workspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Mode.Should().Be(PaidAutonomyMode.RecommendOnly);
        result.Value.BudgetFloorPercent.Should().Be(50m);
        result.Value.WorkspaceId.Should().Be(_workspaceId);
    }

    /// <summary>
    /// A primeira gravação persiste o modo pedido e commita uma vez.
    /// </summary>
    [Fact]
    public async Task Upsert_PrimeiraChamada_DevePersistirECommitar()
    {
        var handler = new UpsertPaidAutonomyPolicyCommandHandler(_policies, _unitOfWork);

        var result = await handler.Handle(
            new UpsertPaidAutonomyPolicyCommand(_workspaceId, PaidAutonomyMode.PauseAndBudgetDown, 40m),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Mode.Should().Be(PaidAutonomyMode.PauseAndBudgetDown);
        result.Value.BudgetFloorPercent.Should().Be(40m);
        _policies.All.Should().ContainSingle();
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Piso zero falha e não commita.
    /// </summary>
    [Fact]
    public async Task Upsert_QuandoPisoZero_DeveFalharSemCommit()
    {
        var handler = new UpsertPaidAutonomyPolicyCommandHandler(_policies, _unitOfWork);

        var result = await handler.Handle(
            new UpsertPaidAutonomyPolicyCommand(_workspaceId, PaidAutonomyMode.PauseAndBudgetDown, 0m),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(PaidErrors.PolicyInvalid.Code);
        _policies.All.Should().BeEmpty();
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Workspace vazio falha sem repositório.
    /// </summary>
    [Fact]
    public async Task Upsert_QuandoWorkspaceVazio_DeveFalhar()
    {
        var handler = new UpsertPaidAutonomyPolicyCommandHandler(_policies, _unitOfWork);

        var result = await handler.Handle(
            new UpsertPaidAutonomyPolicyCommand(Guid.Empty, PaidAutonomyMode.RecommendOnly, null),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    private sealed class InMemoryPaidAutonomyPolicyRepository : IPaidAutonomyPolicyRepository
    {
        private readonly List<PaidAutonomyPolicy> _items = [];

        public IReadOnlyList<PaidAutonomyPolicy> All => _items;

        public Task<PaidAutonomyPolicy?> GetByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.FirstOrDefault(item => item.WorkspaceId == workspaceId));
        }

        public Task AddAsync(PaidAutonomyPolicy policy, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _items.Add(policy);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(PaidAutonomyPolicy policy, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }
}
