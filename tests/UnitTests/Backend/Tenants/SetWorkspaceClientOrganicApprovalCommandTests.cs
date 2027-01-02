using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using NSubstitute;
using Tenants.Application.Persistence;
using Tenants.Application.Workspaces.Commands.SetWorkspaceClientOrganicApproval;
using Tenants.Application.Workspaces.Repositories;
using Xunit;

namespace UnitTests.Backend.Tenants;

/// <summary>
/// Testes da flag de portal de aprovação orgânica no workspace.
/// </summary>
public sealed class SetWorkspaceClientOrganicApprovalCommandTests
{
    /// <summary>
    /// Workspace novo exige o portal por padrão.
    /// </summary>
    [Fact]
    public void Create_DeveNascerComPortalObrigatorio()
    {
        var workspace = Workspace.Create(Guid.NewGuid(), "Cliente", "123.456.789-09", 1000m, "Varejo").Value;
        workspace.ClientOrganicApprovalRequired.Should().BeTrue();
    }

    /// <summary>
    /// O comando persiste a dispensa do portal.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceExiste_DeveAtualizarFlag()
    {
        var workspaceId = Guid.NewGuid();
        var workspace = Workspace.Create(workspaceId, "Cliente", "123.456.789-09", 1000m, "Varejo").Value;
        var repository = Substitute.For<IWorkspaceRepository>();
        repository.GetByIdAsync(workspaceId, Arg.Any<CancellationToken>()).Returns(workspace);
        var unitOfWork = Substitute.For<ITenantUnitOfWork>();
        unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(1);
        var handler = new SetWorkspaceClientOrganicApprovalCommandHandler(repository, unitOfWork);

        var result = await handler.Handle(
            new SetWorkspaceClientOrganicApprovalCommand(workspaceId, Required: false),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        workspace.ClientOrganicApprovalRequired.Should().BeFalse();
        repository.Received(1).Update(workspace);
    }
}
