using Agents.Application.Abstractions;
using Agents.Application.Handoffs.Commands.OpenIdeaPackMediaHandoffs;
using Agents.Domain.Handoffs;
using Agents.Domain.Runs;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes do handoff de mídia após aprovação do pacote de ideias.
/// </summary>
public sealed class OpenIdeaPackMediaHandoffsCommandTests
{
    /// <summary>
    /// Abre ImageGeneration e VideoGeneration sem aposentar o handoff da estratégia.
    /// </summary>
    [Fact]
    public async Task Handle_ComImagemEVideo_DeveAbrirOsDoisDestinos()
    {
        var workspaceId = Guid.NewGuid();
        var sourceId = Guid.NewGuid();
        var stored = new List<AgentHandoff>();
        var strategy = AgentHandoff.Open(
            workspaceId,
            Guid.NewGuid(),
            AgentKind.Strategist,
            AgentKind.SocialIdeation,
            DateTime.UtcNow).Value;
        stored.Add(strategy);

        var repo = Substitute.For<IAgentHandoffRepository>();
        repo.GetCurrentByWorkspaceAndDestinationAsync(workspaceId, Arg.Any<AgentKind>(), Arg.Any<CancellationToken>())
            .Returns(call => stored.FirstOrDefault(item =>
                item.DestinationKind == call.ArgAt<AgentKind>(1) && item.Status == HandoffStatus.Current));
        repo.AddAsync(Arg.Any<AgentHandoff>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                stored.Add(call.Arg<AgentHandoff>());
                return Task.CompletedTask;
            });
        var unitOfWork = Substitute.For<IAgentsUnitOfWork>();
        unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(1);

        var handler = new OpenIdeaPackMediaHandoffsCommandHandler(repo, unitOfWork, TimeProvider.System);
        var result = await handler.Handle(
            new OpenIdeaPackMediaHandoffsCommand(workspaceId, sourceId, IncludeImage: true, IncludeVideo: true),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        stored.Should().Contain(item => item.DestinationKind == AgentKind.SocialIdeation && item.Status == HandoffStatus.Current);
        stored.Should().Contain(item => item.DestinationKind == AgentKind.ImageGeneration);
        stored.Should().Contain(item => item.DestinationKind == AgentKind.VideoGeneration);

        var second = await handler.Handle(
            new OpenIdeaPackMediaHandoffsCommand(workspaceId, sourceId, IncludeImage: true, IncludeVideo: true),
            CancellationToken.None);
        second.IsSuccess.Should().BeTrue();
        stored.Count(item => item.DestinationKind == AgentKind.ImageGeneration).Should().Be(1);
    }

    /// <summary>
    /// Pacote só de imagem não abre VideoGeneration.
    /// </summary>
    [Fact]
    public async Task Handle_SomenteImagem_NaoDeveAbrirVideo()
    {
        var workspaceId = Guid.NewGuid();
        var stored = new List<AgentHandoff>();
        var repo = Substitute.For<IAgentHandoffRepository>();
        repo.GetCurrentByWorkspaceAndDestinationAsync(workspaceId, Arg.Any<AgentKind>(), Arg.Any<CancellationToken>())
            .Returns((AgentHandoff?)null);
        repo.AddAsync(Arg.Any<AgentHandoff>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                stored.Add(call.Arg<AgentHandoff>());
                return Task.CompletedTask;
            });
        var unitOfWork = Substitute.For<IAgentsUnitOfWork>();
        unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(1);

        var handler = new OpenIdeaPackMediaHandoffsCommandHandler(repo, unitOfWork, TimeProvider.System);
        await handler.Handle(
            new OpenIdeaPackMediaHandoffsCommand(workspaceId, Guid.NewGuid(), IncludeImage: true, IncludeVideo: false),
            CancellationToken.None);

        stored.Should().ContainSingle(item => item.DestinationKind == AgentKind.ImageGeneration);
        stored.Should().NotContain(item => item.DestinationKind == AgentKind.VideoGeneration);
    }
}
