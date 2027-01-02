using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;
using UnitTests.Frontend.Common;
using WebApp.Components.Social;
using WebApp.Services.Social;
using Xunit;

namespace UnitTests.Frontend.Social;

/// <summary>
/// Testes bUnit do painel <see cref="IdeaPackPanel"/> (roadmap 02, fase 6).
/// </summary>
public sealed class IdeaPackPanelTests : BunitTestBase
{
    private readonly ISocialPublishingClient _socialClient = Substitute.For<ISocialPublishingClient>();

    /// <summary>
    /// Registra mock do cliente social.
    /// </summary>
    public IdeaPackPanelTests()
    {
        Services.AddSingleton(_socialClient);
        _socialClient.ListIdeaPacksAsync(Arg.Any<Guid>(), Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<ContentIdeaPackDto>>.Success(Array.Empty<ContentIdeaPackDto>())));
    }

    /// <summary>
    /// Geração em andamento exibe o estado Running.
    /// </summary>
    [Fact]
    public async Task Panel_WhenGenerating_ShouldShowRunningState()
    {
        var workspaceId = Guid.NewGuid();
        var started = new TaskCompletionSource<Result<ContentIdeaPackDto>>();
        _socialClient.GenerateIdeaPackAsync(
                workspaceId,
                Arg.Any<DateOnly>(),
                Arg.Any<DateOnly>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(started.Task);

        var cut = RenderPanel(workspaceId);
        await cut.Find("[data-testid='idea-pack-generate']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        var confirmClick = cut.Find("[data-testid='generate-idea-pack-confirm']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.WaitForAssertion(() => cut.Find("[data-testid='idea-pack-running']").TextContent.Should().Contain("Gerando"));
        started.SetResult(Result<ContentIdeaPackDto>.Success(SamplePack(workspaceId, ContentIdeaPackStatus.Proposed)));
        await confirmClick;
    }

    /// <summary>
    /// Sem estratégia vigente o painel mostra Social.StrategyRequired.
    /// </summary>
    [Fact]
    public async Task Panel_WhenStrategyRequired_ShouldShowStableError()
    {
        var workspaceId = Guid.NewGuid();
        _socialClient.GenerateIdeaPackAsync(
                workspaceId,
                Arg.Any<DateOnly>(),
                Arg.Any<DateOnly>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<ContentIdeaPackDto>.Failure(SocialErrors.StrategyRequired)));

        var cut = RenderPanel(workspaceId);
        await cut.Find("[data-testid='idea-pack-generate']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await cut.Find("[data-testid='generate-idea-pack-confirm']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.Find("[data-testid='idea-pack-error']").TextContent.Should().Contain("Social.StrategyRequired");
    }

    /// <summary>
    /// Flag desligada mostra Agents.AgentDisabled e não esconde o fallback.
    /// </summary>
    [Fact]
    public async Task Panel_WhenAgentDisabled_ShouldShowStableError()
    {
        var workspaceId = Guid.NewGuid();
        _socialClient.GenerateIdeaPackAsync(
                workspaceId,
                Arg.Any<DateOnly>(),
                Arg.Any<DateOnly>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<ContentIdeaPackDto>.Failure(
                Error.Forbidden("Agents.AgentDisabled", "Agente desligado."))));

        var cut = RenderPanel(workspaceId);
        await cut.Find("[data-testid='idea-pack-generate']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await cut.Find("[data-testid='generate-idea-pack-confirm']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.Find("[data-testid='idea-pack-error']").TextContent.Should().Contain("Agents.AgentDisabled");
        cut.Find("[data-testid='idea-pack-fallback-hint']").Should().NotBeNull();
    }

    /// <summary>
    /// Lista ideias agrupadas por formato e omite as dropadas.
    /// </summary>
    [Fact]
    public void Panel_WithPack_ShouldGroupByFormatAndHideDropped()
    {
        var workspaceId = Guid.NewGuid();
        var pack = SamplePack(workspaceId, ContentIdeaPackStatus.Proposed, includeDropped: true);
        _socialClient.ListIdeaPacksAsync(workspaceId, Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<ContentIdeaPackDto>>.Success([pack])));

        var cut = RenderPanel(workspaceId);

        cut.Find("[data-testid='idea-pack-format-FeedImage']").Should().NotBeNull();
        cut.Find("[data-testid='idea-pack-format-Reel']").Should().NotBeNull();
        cut.Markup.Should().Contain("Gancho feed");
        cut.Markup.Should().NotContain("Gancho dropado");
    }

    /// <summary>
    /// Edição de gancho chama revise e recarrega o pacote.
    /// </summary>
    [Fact]
    public async Task Panel_EditHook_ShouldCallRevise()
    {
        var workspaceId = Guid.NewGuid();
        var pack = SamplePack(workspaceId, ContentIdeaPackStatus.Proposed);
        var idea = pack.Ideas[0];
        _socialClient.ListIdeaPacksAsync(workspaceId, Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<ContentIdeaPackDto>>.Success([pack])));
        _socialClient.ReviseIdeaAsync(
                workspaceId,
                pack.Id,
                idea.Id,
                "Novo gancho",
                idea.Angle,
                idea.Cta,
                idea.VisualDirection,
                idea.Scenes,
                idea.Slides,
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IdeaPackMutationDto>.Success(
                new IdeaPackMutationDto(pack.Id, ContentIdeaPackStatus.Proposed))));
        _socialClient.GetIdeaPackAsync(workspaceId, pack.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<ContentIdeaPackDto>.Success(pack with
            {
                Ideas = [idea with { Hook = "Novo gancho" }, pack.Ideas[1]]
            })));

        var cut = RenderPanel(workspaceId);
        await cut.Find($"[data-testid='idea-pack-edit-{idea.Id}']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await cut.Find("[data-testid='idea-pack-hook-editor']").ChangeAsync("Novo gancho");
        await cut.Find("[data-testid='idea-pack-save-hook']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await _socialClient.Received(1).ReviseIdeaAsync(
            workspaceId,
            pack.Id,
            idea.Id,
            "Novo gancho",
            idea.Angle,
            idea.Cta,
            idea.VisualDirection,
            idea.Scenes,
            idea.Slides,
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Drop chama a API e tira a ideia da lista operacional.
    /// </summary>
    [Fact]
    public async Task Panel_DropIdea_ShouldCallDrop()
    {
        var workspaceId = Guid.NewGuid();
        var pack = SamplePack(workspaceId, ContentIdeaPackStatus.Proposed);
        var idea = pack.Ideas[0];
        _socialClient.ListIdeaPacksAsync(workspaceId, Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<ContentIdeaPackDto>>.Success([pack])));
        _socialClient.DropIdeaAsync(workspaceId, pack.Id, idea.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IdeaPackMutationDto>.Success(
                new IdeaPackMutationDto(pack.Id, ContentIdeaPackStatus.Proposed))));
        _socialClient.GetIdeaPackAsync(workspaceId, pack.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<ContentIdeaPackDto>.Success(pack with
            {
                Ideas = [idea with { Dropped = true }, pack.Ideas[1]]
            })));

        var cut = RenderPanel(workspaceId);
        await cut.Find($"[data-testid='idea-pack-drop-{idea.Id}']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await _socialClient.Received(1).DropIdeaAsync(workspaceId, pack.Id, idea.Id, Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Gate recusado na edição mostra Social.IdeaPackInvalid e preserva o gancho.
    /// </summary>
    [Fact]
    public async Task Panel_WhenReviseInvalid_ShouldKeepPreviousHook()
    {
        var workspaceId = Guid.NewGuid();
        var pack = SamplePack(workspaceId, ContentIdeaPackStatus.Proposed);
        var idea = pack.Ideas[0];
        _socialClient.ListIdeaPacksAsync(workspaceId, Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<ContentIdeaPackDto>>.Success([pack])));
        _socialClient.ReviseIdeaAsync(
                workspaceId,
                pack.Id,
                idea.Id,
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<ContentIdeaScene>>(),
                Arg.Any<IReadOnlyList<ContentIdeaSlide>>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IdeaPackMutationDto>.Failure(SocialErrors.IdeaPackInvalid)));

        var cut = RenderPanel(workspaceId);
        await cut.Find($"[data-testid='idea-pack-edit-{idea.Id}']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await cut.Find("[data-testid='idea-pack-hook-editor']").ChangeAsync("Gancho ilegal");
        await cut.Find("[data-testid='idea-pack-save-hook']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.Find("[data-testid='idea-pack-error']").TextContent.Should().Contain("Social.IdeaPackInvalid");
        cut.Markup.Should().Contain("Gancho feed");
    }

    /// <summary>
    /// Envio ao cliente mostra o link quando o submit devolve token.
    /// </summary>
    [Fact]
    public async Task Panel_Submit_ShouldShowApprovalLinkWhenTokenIssued()
    {
        var workspaceId = Guid.NewGuid();
        var pack = SamplePack(workspaceId, ContentIdeaPackStatus.Proposed);
        _socialClient.ListIdeaPacksAsync(workspaceId, Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<ContentIdeaPackDto>>.Success([pack])));
        _socialClient.SubmitIdeaPackAsync(workspaceId, pack.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IdeaPackSubmittedDto>.Success(
                new IdeaPackSubmittedDto(pack.Id, ContentIdeaPackStatus.PendingApproval, "tok123", DateTime.UtcNow.AddDays(14), "/approve/tok123"))));
        _socialClient.GetIdeaPackAsync(workspaceId, pack.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<ContentIdeaPackDto>.Success(pack with { Status = ContentIdeaPackStatus.PendingApproval })));

        var cut = RenderPanel(workspaceId);
        await cut.Find("[data-testid='idea-pack-submit']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.Find("[data-testid='idea-pack-approval-link']").GetAttribute("href").Should().Contain("/approve/tok123");
    }

    /// <summary>
    /// Pacote pendente mostra espera e ações internas da agência.
    /// </summary>
    [Fact]
    public void Panel_PendingApproval_ShouldShowWaitingAndAgencyActions()
    {
        var workspaceId = Guid.NewGuid();
        var pack = SamplePack(workspaceId, ContentIdeaPackStatus.PendingApproval);
        _socialClient.ListIdeaPacksAsync(workspaceId, Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<ContentIdeaPackDto>>.Success([pack])));

        var cut = RenderPanel(workspaceId);

        cut.Find("[data-testid='idea-pack-pending']").Should().NotBeNull();
        cut.Find("[data-testid='idea-pack-agency-approve']").Should().NotBeNull();
        cut.Find("[data-testid='idea-pack-agency-reject']").Should().NotBeNull();
    }

    /// <summary>
    /// Pacote aprovado com falhas oferece retry de materialização.
    /// </summary>
    [Fact]
    public async Task Panel_ApprovedWithFailedSlots_ShouldRetryMaterialize()
    {
        var workspaceId = Guid.NewGuid();
        var pack = SamplePack(workspaceId, ContentIdeaPackStatus.Approved) with
        {
            FailedSlots =
            [
                new FailedIdeaSlotDto(Guid.NewGuid(), new DateOnly(2026, 11, 2), "Social.CopyGenerationFailed", "Falha de cópia.")
            ]
        };
        _socialClient.ListIdeaPacksAsync(workspaceId, Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<ContentIdeaPackDto>>.Success([pack])));
        _socialClient.MaterializeIdeaPackAsync(workspaceId, pack.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<MaterializedIdeaPackDto>.Success(
                new MaterializedIdeaPackDto(pack.Id, [Guid.NewGuid()], []))));
        _socialClient.GetIdeaPackAsync(workspaceId, pack.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<ContentIdeaPackDto>.Success(pack with { FailedSlots = [] })));

        var cut = RenderPanel(workspaceId);
        await cut.Find("[data-testid='idea-pack-retry-materialize']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await _socialClient.Received(1).MaterializeIdeaPackAsync(workspaceId, pack.Id, Arg.Any<CancellationToken>());
    }

    private IRenderedComponent<IdeaPackPanel> RenderPanel(Guid workspaceId) =>
        Render<IdeaPackPanel>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.RangeStart, new DateOnly(2026, 11, 1))
            .Add(x => x.RangeEnd, new DateOnly(2026, 11, 30))
            .Add(x => x.TimeZoneId, "America/Sao_Paulo"));

    private static ContentIdeaPackDto SamplePack(
        Guid workspaceId,
        ContentIdeaPackStatus status,
        bool includeDropped = false)
    {
        var feed = new ContentIdeaDto(
            Guid.NewGuid(),
            new DateOnly(2026, 11, 2),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Gancho feed",
            "Ângulo",
            "CTA",
            Guid.NewGuid(),
            "plan.d30.0",
            "Direção",
            [],
            [],
            false);
        var reel = new ContentIdeaDto(
            Guid.NewGuid(),
            new DateOnly(2026, 11, 3),
            OrganicPlatform.Instagram,
            OrganicPostFormat.Reel,
            ContentPillar.Connection,
            "Gancho reel",
            "Ângulo",
            "CTA",
            feed.StrategyProposalId,
            "plan.d30.1",
            null,
            [new ContentIdeaScene("Cena 1")],
            [],
            false);
        var ideas = new List<ContentIdeaDto> { feed, reel };
        if (includeDropped)
        {
            ideas.Add(feed with { Id = Guid.NewGuid(), Hook = "Gancho dropado", Dropped = true });
        }

        return new ContentIdeaPackDto(
            Guid.NewGuid(),
            workspaceId,
            Guid.NewGuid(),
            feed.StrategyProposalId,
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            "America/Sao_Paulo",
            5,
            status,
            ideas);
    }
}
