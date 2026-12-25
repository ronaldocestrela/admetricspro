using Agents.Application.Proposals.DTOs;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Tenants.Application.Audit.Repositories;
using Tenants.Application.Persistence;
using WebApi.ProposalAudit;
using Xunit;

namespace UnitTests.Backend.Agents.WebApi;

/// <summary>
/// Testes do registro de auditoria da decisão humana no host (Subfase 4.2.3).
/// </summary>
public sealed class AgentsProposalDecisionAuditTests
{
    private static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly Guid ProposalId = Guid.Parse("a1b2c3d4-e5f6-4789-abcd-ef0123456789");
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid RunId = Guid.Parse("9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d");

    private readonly ITenantAuditLogRepository _auditRepository = Substitute.For<ITenantAuditLogRepository>();
    private readonly ITenantUnitOfWork _unitOfWork = Substitute.For<ITenantUnitOfWork>();
    private readonly ICurrentUserContext _currentUser = Substitute.For<ICurrentUserContext>();

    /// <summary>
    /// Inicializa o operador autenticado da auditoria.
    /// </summary>
    public AgentsProposalDecisionAuditTests()
    {
        _currentUser.UserId.Returns(UserId);
        _currentUser.UserEmail.Returns("gestor@agencia.test");
        _currentUser.IsAuthenticated.Returns(true);
    }

    /// <summary>
    /// Aprovar grava Agents.ProposalApproved com usuário, e-mail, recurso e IP.
    /// </summary>
    [Fact]
    public async Task RecordAsync_QuandoAprovada_DeveGravarAgentsProposalApproved()
    {
        TenantAuditLog? stored = null;
        _auditRepository.AddAsync(Arg.Do<TenantAuditLog>(entry => stored = entry), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var audit = CreateAudit();

        await audit.RecordAsync(ApprovedDecision("pode seguir"), "203.0.113.10", CancellationToken.None);

        stored.Should().NotBeNull();
        stored!.Action.Should().Be("Agents.ProposalApproved");
        stored.Resource.Should().Be("AgentProposal");
        stored.ResourceId.Should().Be(ProposalId.ToString());
        stored.UserId.Should().Be(UserId);
        stored.UserEmail.Should().Be("gestor@agencia.test");
        stored.IpAddress.Should().Be("203.0.113.10");
        stored.Details.Should().Contain(WorkspaceId.ToString());
        stored.Details.Should().Contain("Seo");
        stored.Details.Should().Contain("1");
        stored.Details.Should().Contain("pode seguir");
        stored.Details.Should().NotContain("payload");
        stored.Details.Should().NotContain("schema");
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Recusar grava Agents.ProposalRejected.
    /// </summary>
    [Fact]
    public async Task RecordAsync_QuandoRecusada_DeveGravarAgentsProposalRejected()
    {
        TenantAuditLog? stored = null;
        _auditRepository.AddAsync(Arg.Do<TenantAuditLog>(entry => stored = entry), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var audit = CreateAudit();

        await audit.RecordAsync(RejectedDecision("fora do briefing"), "198.51.100.20", CancellationToken.None);

        stored.Should().NotBeNull();
        stored!.Action.Should().Be("Agents.ProposalRejected");
        stored.Resource.Should().Be("AgentProposal");
        stored.Details.Should().Contain("fora do briefing");
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Falha ao criar o log não commita e não lança.
    /// </summary>
    [Fact]
    public async Task RecordAsync_QuandoEmailAusente_NaoDeveCommitar()
    {
        _currentUser.UserEmail.Returns((string?)null);
        var audit = CreateAudit();

        var act = async () => await audit.RecordAsync(ApprovedDecision(null), "203.0.113.10", CancellationToken.None);

        await act.Should().NotThrowAsync();
        await _auditRepository.DidNotReceive().AddAsync(Arg.Any<TenantAuditLog>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    private AgentsProposalDecisionAudit CreateAudit() =>
        new(_auditRepository, _unitOfWork, _currentUser, NullLogger<AgentsProposalDecisionAudit>.Instance);

    private static AgentProposalDecisionDto ApprovedDecision(string? comment) =>
        new(
            ProposalId,
            WorkspaceId,
            AgentKind.Seo,
            RunId,
            1,
            ProposalStatus.Approved,
            UserId,
            new DateTime(2026, 12, 20, 21, 0, 0, DateTimeKind.Utc),
            comment);

    private static AgentProposalDecisionDto RejectedDecision(string comment) =>
        new(
            ProposalId,
            WorkspaceId,
            AgentKind.Seo,
            RunId,
            1,
            ProposalStatus.Rejected,
            UserId,
            new DateTime(2026, 12, 20, 21, 0, 0, DateTimeKind.Utc),
            comment);
}
