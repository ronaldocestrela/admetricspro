using Agents.Application.Proposals.Commands.DecideAgentProposal;
using Agents.Application.Proposals.DTOs;
using Agents.Domain;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using WebApi.ProposalAudit;
using WebApi.Controllers.v1;
using Xunit;
using BuildingBlocks.Application.Messaging;

namespace UnitTests.Backend.Agents.WebApi;

/// <summary>
/// Testes do disparo de auditoria pelo <see cref="AgentsController"/> após a decisão.
/// </summary>
public sealed class AgentsControllerDecisionAuditTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid ProposalId = Guid.Parse("a1b2c3d4-e5f6-4789-abcd-ef0123456789");
    private static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private readonly ICommandBus _sender = Substitute.For<ICommandBus>();
    private readonly IAgentsProposalDecisionAudit _audit = Substitute.For<IAgentsProposalDecisionAudit>();
    private readonly ITenantContextAccessor _tenants = Substitute.For<ITenantContextAccessor>();

    /// <summary>
    /// Sucesso dispara a auditoria com o DTO devolvido pelo comando.
    /// </summary>
    [Fact]
    public async Task ApproveProposal_QuandoSucesso_DeveDispararAuditoria()
    {
        var dto = DecisionDto(ProposalStatus.Approved, "segue");
        _sender.SendAsync(Arg.Any<DecideAgentProposalCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<AgentProposalDecisionDto>.Success(dto));
        var controller = CreateController();

        var action = await controller.ApproveProposal(
            ProposalId,
            WorkspaceId,
            new DecideAgentProposalRequest("segue"),
            CancellationToken.None);

        action.Result.Should().BeOfType<OkObjectResult>();
        await _audit.Received(1).RecordAsync(dto, Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Falha do comando não grava auditoria.
    /// </summary>
    [Fact]
    public async Task RejectProposal_QuandoFalha_NaoDeveDispararAuditoria()
    {
        _sender.SendAsync(Arg.Any<DecideAgentProposalCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<AgentProposalDecisionDto>.Failure(AgentsErrors.RejectCommentRequired));
        var controller = CreateController();

        var action = await controller.RejectProposal(
            ProposalId,
            WorkspaceId,
            new DecideAgentProposalRequest(""),
            CancellationToken.None);

        action.Result.Should().BeOfType<BadRequestObjectResult>();
        await _audit.DidNotReceive().RecordAsync(
            Arg.Any<AgentProposalDecisionDto>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    private AgentsController CreateController() =>
        new(_sender, _audit, _tenants)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };

    private static AgentProposalDecisionDto DecisionDto(ProposalStatus status, string? comment) =>
        new(
            ProposalId,
            WorkspaceId,
            AgentKind.Seo,
            Guid.Parse("9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d"),
            1,
            status,
            UserId,
            DateTime.UtcNow,
            comment);
}
