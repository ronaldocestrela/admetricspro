using Agents.Application.Abstractions;
using Agents.Application.Status.Queries.GetAgentsModuleStatus;
using Agents.Domain;
using Agents.Domain.Proposals;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes unitários do manipulador <see cref="GetAgentsModuleStatusQueryHandler"/>.
/// </summary>
public sealed class GetAgentsModuleStatusQueryHandlerTests
{
    private readonly IAgentRunRepository _runs = Substitute.For<IAgentRunRepository>();
    private readonly IAgentProposalRepository _proposals = Substitute.For<IAgentProposalRepository>();
    private readonly GetAgentsModuleStatusQueryHandler _handler;

    /// <summary>
    /// Inicializa a suíte com repositórios substituídos.
    /// </summary>
    public GetAgentsModuleStatusQueryHandlerTests()
    {
        _handler = new GetAgentsModuleStatusQueryHandler(_runs, _proposals);
    }

    /// <summary>
    /// Workspace vazio não consulta repositórios e retorna Agents.WorkspaceRequired.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceVazio_DeveFalharSemChamarRepositorios()
    {
        var result = await _handler.Handle(new GetAgentsModuleStatusQuery(Guid.Empty), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        await _runs.DidNotReceive().CountByWorkspaceAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _proposals.DidNotReceive()
            .CountByWorkspaceAndStatusAsync(Arg.Any<Guid>(), Arg.Any<ProposalStatus>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Contagens de execuções e aprovações pendentes refletem os repositórios.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceValido_DeveRetornarContagens()
    {
        var workspaceId = Guid.NewGuid();
        _runs.CountByWorkspaceAsync(workspaceId, Arg.Any<CancellationToken>()).Returns(3);
        _proposals.CountByWorkspaceAndStatusAsync(
                workspaceId,
                ProposalStatus.PendingApproval,
                Arg.Any<CancellationToken>())
            .Returns(2);

        var result = await _handler.Handle(new GetAgentsModuleStatusQuery(workspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Runs.Should().Be(3);
        result.Value.PendingApprovals.Should().Be(2);
    }

    /// <summary>
    /// Workspace sem dados retorna zeros.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoSemDados_DeveRetornarZeros()
    {
        var workspaceId = Guid.NewGuid();
        _runs.CountByWorkspaceAsync(workspaceId, Arg.Any<CancellationToken>()).Returns(0);
        _proposals.CountByWorkspaceAndStatusAsync(
                workspaceId,
                ProposalStatus.PendingApproval,
                Arg.Any<CancellationToken>())
            .Returns(0);

        var result = await _handler.Handle(new GetAgentsModuleStatusQuery(workspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Runs.Should().Be(0);
        result.Value.PendingApprovals.Should().Be(0);
    }
}
