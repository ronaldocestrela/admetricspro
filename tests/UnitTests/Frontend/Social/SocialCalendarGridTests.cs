using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using SocialPublishing.Application.Approvals.DTOs;
using SocialPublishing.Application.Posts.DTOs;
using SocialPublishing.Application.Traction.DTOs;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;
using UnitTests.Frontend.Common;
using WebApp.Components.Social;
using WebApp.Services.Social;
using WebApp.State;
using Xunit;

namespace UnitTests.Frontend.Social;

/// <summary>
/// Testes bUnit da grade <see cref="SocialCalendarGrid"/> e da página <see cref="SocialCalendarPage"/>.
/// </summary>
public sealed class SocialCalendarGridTests : BunitTestBase
{
    private const string TimeZoneId = "America/Sao_Paulo";
    private readonly ISocialPublishingClient _socialClient = Substitute.For<ISocialPublishingClient>();

    /// <summary>
    /// Registra mock do cliente social.
    /// </summary>
    public SocialCalendarGridTests()
    {
        Services.AddSingleton(_socialClient);
        Services.AddSingleton<ISocialMediaPreviewCache, SocialMediaPreviewCache>();
        _socialClient.ListBoostSuggestionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<PaidBoostSuggestionDto>>.Success(Array.Empty<PaidBoostSuggestionDto>())));
        _socialClient.ListIdeaPacksAsync(Arg.Any<Guid>(), Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<SocialPublishing.Application.Ideation.DTOs.ContentIdeaPackDto>>.Success(
                Array.Empty<SocialPublishing.Application.Ideation.DTOs.ContentIdeaPackDto>())));
    }

    /// <summary>
    /// A grade inclui o banner de sugestão de impulsionamento como filho.
    /// </summary>
    [Fact]
    public void Grid_ShouldRenderBoostSuggestionBannerChild()
    {
        var workspaceId = Guid.NewGuid();
        _socialClient.ListBoostSuggestionsAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<PaidBoostSuggestionDto>>.Success(Array.Empty<PaidBoostSuggestionDto>())));

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, Array.Empty<OrganicPostDto>()));

        cut.Find("[data-testid='boost-suggestion-banner-host']").Should().NotBeNull();
        _socialClient.Received(1).ListBoostSuggestionsAsync(workspaceId, Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Modo Month renderiza células do mês civil com dias de preenchimento.
    /// </summary>
    [Fact]
    public void Grid_MonthView_ShouldRenderMonthCellsWithPaddingDays()
    {
        var workspaceId = Guid.NewGuid();
        _socialClient.ListBoostSuggestionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<PaidBoostSuggestionDto>>.Success(Array.Empty<PaidBoostSuggestionDto>())));
        var anchor = new DateOnly(2026, 11, 15);

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, anchor)
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, Array.Empty<OrganicPostDto>()));

        cut.Find("[data-testid='calendar-day-2026-10-26']").Should().NotBeNull();
        cut.Find("[data-testid='calendar-day-2026-11-01']").Should().NotBeNull();
        cut.Find("[data-testid='calendar-day-2026-11-30']").Should().NotBeNull();
        cut.Find("[data-testid='calendar-day-2026-12-06']").Should().NotBeNull();
        cut.FindAll(".social-calendar-weekday").Count.Should().Be(7);
    }

    /// <summary>
    /// Modo Week renderiza exatamente sete colunas da semana da âncora.
    /// </summary>
    [Fact]
    public void Grid_WeekView_ShouldRenderSevenWeekColumns()
    {
        var workspaceId = Guid.NewGuid();
        _socialClient.ListBoostSuggestionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<PaidBoostSuggestionDto>>.Success(Array.Empty<PaidBoostSuggestionDto>())));
        var anchor = new DateOnly(2026, 11, 3);

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Week)
            .Add(x => x.AnchorDate, anchor)
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, Array.Empty<OrganicPostDto>()));

        cut.FindAll("[data-testid^='calendar-day-']").Count.Should().Be(7);
        cut.Find("[data-testid='calendar-day-2026-11-02']").Should().NotBeNull();
        cut.Find("[data-testid='calendar-day-2026-11-08']").Should().NotBeNull();
    }

    /// <summary>
    /// Post aparece no dia civil convertido a partir do UTC.
    /// </summary>
    [Fact]
    public void Grid_ShouldPlacePostOnLocalDayFromUtc()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = CreatePost(postId, workspaceId, new DateTime(2026, 11, 3, 13, 0, 0, DateTimeKind.Utc), OrganicPostStatus.Scheduled);

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        var dayCell = cut.Find("[data-testid='calendar-day-2026-11-03']");
        dayCell.QuerySelector($"[data-testid='post-card-{postId}']").Should().NotBeNull();
    }

    /// <summary>
    /// Post reagendável expõe atributo draggable em string literal "true".
    /// </summary>
    [Fact]
    public void Grid_ScheduledPost_ShouldRenderDraggableTrue()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = CreatePost(postId, workspaceId, new DateTime(2026, 11, 3, 13, 0, 0, DateTimeKind.Utc), OrganicPostStatus.Scheduled);

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        cut.Find($"[data-testid='post-card-{postId}']").GetAttribute("draggable").Should().Be("true");
    }

    /// <summary>
    /// Post publicado renderiza draggable="false" e não expõe alça de arraste.
    /// </summary>
    [Fact]
    public void Grid_PublishedPost_ShouldRenderDraggableFalse()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = CreatePost(postId, workspaceId, new DateTime(2026, 11, 3, 13, 0, 0, DateTimeKind.Utc), OrganicPostStatus.Published);

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        cut.Find($"[data-testid='post-card-{postId}']").GetAttribute("draggable").Should().Be("false");
        cut.FindAll($"[data-testid='drag-handle-{postId}']").Count.Should().Be(0);
    }

    /// <summary>
    /// Clique no card abre o diálogo de detalhe com legenda completa e metadados.
    /// </summary>
    [Fact]
    public void Grid_WhenCardClicked_ShouldOpenDetailWithFullCaptionAndMetadata()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var longCaption = new string('A', 100);
        var scheduledUtc = new DateTime(2026, 11, 3, 16, 0, 0, DateTimeKind.Utc);
        var post = CreatePost(postId, workspaceId, scheduledUtc, OrganicPostStatus.Scheduled, longCaption);

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        cut.Find($"[data-testid='post-card-{postId}']").Click();

        cut.Find("[data-testid='organic-post-detail-dialog']").Should().NotBeNull();
        cut.Find("[data-testid='organic-post-detail-caption-body']").TextContent.Should().Be(longCaption);
        cut.Find("[data-testid='organic-post-detail-meta-platform']").TextContent.Should().Contain("Instagram");
        cut.Find("[data-testid='organic-post-detail-meta-format']").TextContent.Should().Contain("Imagem");
        cut.Find("[data-testid='organic-post-detail-meta-scheduled']").TextContent.Should().Contain("03/11/2026");
        cut.Find("[data-testid='organic-post-status-badge']").TextContent.Should().Contain("Agendado");
    }

    /// <summary>
    /// Ao abrir o detalhe, exibe o comentário de alteração solicitada pelo cliente.
    /// </summary>
    [Fact]
    public void Grid_WhenDetailOpened_WithClientApprovalComment_ShouldShowClientChangeBlock()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var comment = "Trocar a primeira frase e suavizar o CTA.";
        var post = CreatePost(
            postId,
            workspaceId,
            new DateTime(2026, 11, 8, 14, 0, 0, DateTimeKind.Utc),
            OrganicPostStatus.ChangesRequested,
            clientApprovalComment: comment);

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        cut.Find($"[data-testid='post-card-{postId}']").Click();

        cut.Find("[data-testid='organic-post-detail-client-change']").TextContent.Should().Contain(comment);
        cut.Find("[data-testid='organic-post-detail-caption-editor']").Should().NotBeNull();
        cut.Find("[data-testid='organic-post-detail-submit-for-approval']").Should().NotBeNull();
        cut.Find($"[data-testid='post-card-{postId}']").GetAttribute("draggable").Should().Be("true");
    }

    /// <summary>
    /// Salvar legenda em ChangesRequested chama a API e atualiza o editor.
    /// </summary>
    [Fact]
    public async Task Grid_WhenSaveCaptionInChangesRequested_ShouldCallReviseAndUpdateEditor()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var comment = "Suavizar CTA.";
        var caption = "Legenda original";
        var post = CreatePost(
            postId,
            workspaceId,
            new DateTime(2026, 11, 8, 14, 0, 0, DateTimeKind.Utc),
            OrganicPostStatus.ChangesRequested,
            caption,
            clientApprovalComment: comment);
        var revised = post with { Caption = "Legenda revisada pelo gestor" };

        _socialClient.ReviseCaptionAsync(workspaceId, postId, "Legenda revisada pelo gestor", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<OrganicPostDto>.Success(revised)));

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        cut.Find($"[data-testid='post-card-{postId}']").Click();
        var editor = cut.Find("[data-testid='organic-post-detail-caption-editor']");
        editor.Change("Legenda revisada pelo gestor");
        await cut.Find("[data-testid='organic-post-detail-save-caption']").ClickAsync();

        await _socialClient.Received(1).ReviseCaptionAsync(
            workspaceId,
            postId,
            "Legenda revisada pelo gestor",
            Arg.Any<CancellationToken>());

        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='organic-post-detail-caption-editor']").GetAttribute("value")
                .Should().Be("Legenda revisada pelo gestor"));
    }

    /// <summary>
    /// Sem comentário do cliente, o bloco de alteração solicitada não é renderizado.
    /// </summary>
    [Fact]
    public void Grid_WhenDetailOpened_WithoutClientApprovalComment_ShouldNotShowClientChangeBlock()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = CreatePost(
            postId,
            workspaceId,
            new DateTime(2026, 11, 8, 14, 0, 0, DateTimeKind.Utc),
            OrganicPostStatus.PendingApproval);

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        cut.Find($"[data-testid='post-card-{postId}']").Click();

        cut.FindAll("[data-testid='organic-post-detail-client-change']").Count.Should().Be(0);
    }

    /// <summary>
    /// Legenda com <c>\n</c> literal não exibe o escape e separa hashtags em chips.
    /// </summary>
    [Fact]
    public void Grid_WhenDetailOpened_WithLiteralNewlines_ShouldFormatCaptionAndMetadata()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var caption = "Linha um\\n\\nLinha dois\\n\\n#Marca #Nicho";
        var scheduledUtc = new DateTime(2026, 11, 19, 13, 0, 0, DateTimeKind.Utc);
        var post = CreatePost(postId, workspaceId, scheduledUtc, OrganicPostStatus.Draft, caption);

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        cut.Find($"[data-testid='post-card-{postId}']").Click();

        var editor = cut.Find("[data-testid='organic-post-detail-caption-editor']");
        editor.GetAttribute("value").Should().Contain("Linha um");
        editor.GetAttribute("value").Should().Contain("Linha dois");
        editor.GetAttribute("value").Should().Contain("#Marca");

        cut.Find("[data-testid='organic-post-detail-status-row']").Should().NotBeNull();
        cut.Find("[data-testid='organic-post-detail-pillar-row']").Should().NotBeNull();
        cut.Find("[data-testid='organic-post-detail-meta-platform']").Should().NotBeNull();
        cut.Find("[data-testid='organic-post-detail-meta-format']").Should().NotBeNull();
        cut.Find("[data-testid='organic-post-detail-meta-scheduled']").Should().NotBeNull();
    }

    /// <summary>
    /// Prévia do card não exibe sequência literal <c>\n</c>.
    /// </summary>
    [Fact]
    public void Grid_CardPreview_ShouldCollapseLiteralNewlines()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var caption = "Abertura\\n\\nContinuação";
        var post = CreatePost(postId, workspaceId, new DateTime(2026, 11, 19, 13, 0, 0, DateTimeKind.Utc), OrganicPostStatus.Draft, caption);

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        cut.Find($"[data-testid='post-card-{postId}'] .social-calendar-post-caption").TextContent
            .Should().NotContain("\\n")
            .And.Contain("Abertura")
            .And.Contain("Continuação");
    }

    /// <summary>
    /// Fechar o diálogo de detalhe remove o painel.
    /// </summary>
    [Fact]
    public void Grid_WhenDetailClosed_ShouldRemoveDialog()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = CreatePost(postId, workspaceId, new DateTime(2026, 11, 3, 13, 0, 0, DateTimeKind.Utc), OrganicPostStatus.Scheduled);

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        cut.Find($"[data-testid='post-card-{postId}']").Click();
        cut.Find("[data-testid='organic-post-detail-close']").Click();
        cut.FindAll("[data-testid='organic-post-detail-dialog']").Count.Should().Be(0);
    }

    /// <summary>
    /// Clique imediatamente após dragstart não abre o detalhe (supressão pós-arraste).
    /// </summary>
    [Fact]
    public async Task Grid_WhenClickAfterDragStart_ShouldNotOpenDetail()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = CreatePost(postId, workspaceId, new DateTime(2026, 11, 3, 13, 0, 0, DateTimeKind.Utc), OrganicPostStatus.Scheduled);

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        await cut.Find($"[data-testid='post-card-{postId}']").TriggerEventAsync("ondragstart", new Microsoft.AspNetCore.Components.Web.DragEventArgs());
        await cut.Find($"[data-testid='post-card-{postId}']").TriggerEventAsync("ondragend", new Microsoft.AspNetCore.Components.Web.DragEventArgs());
        cut.Find($"[data-testid='post-card-{postId}']").Click();

        cut.FindAll("[data-testid='organic-post-detail-dialog']").Count.Should().Be(0);
    }

    /// <summary>
    /// Soltar post agendado em outro dia chama RescheduleAsync com UTC preservando hora local.
    /// </summary>
    [Fact]
    public async Task Grid_WhenDropScheduledPost_ShouldCallRescheduleWithPreservedLocalTime()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var scheduledUtc = new DateTime(2026, 11, 3, 13, 0, 0, DateTimeKind.Utc);
        var post = CreatePost(postId, workspaceId, scheduledUtc, OrganicPostStatus.Scheduled);
        var expectedUtc = new DateTime(2026, 11, 10, 13, 0, 0, DateTimeKind.Utc);

        DateTime capturedUtc = default;
        _socialClient.RescheduleAsync(
                workspaceId,
                postId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                capturedUtc = call.ArgAt<DateTime>(2);
                return Task.FromResult(Result<OrganicPostDto>.Success(post with { ScheduledAtUtc = capturedUtc }));
            });

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        await cut.Find($"[data-testid='post-card-{postId}']").TriggerEventAsync("ondragstart", new Microsoft.AspNetCore.Components.Web.DragEventArgs());
        await cut.Find("[data-testid='calendar-day-2026-11-10']").TriggerEventAsync("ondrop", new Microsoft.AspNetCore.Components.Web.DragEventArgs());

        await _socialClient.Received(1).RescheduleAsync(
            workspaceId,
            postId,
            Arg.Any<DateTime>(),
            Arg.Any<CancellationToken>());

        capturedUtc.Should().Be(expectedUtc);
    }

    /// <summary>
    /// Falha ao reagendar reverte o card e exibe a mensagem de erro.
    /// </summary>
    [Fact]
    public async Task Grid_WhenRescheduleFails_ShouldRevertPostAndShowError()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = CreatePost(postId, workspaceId, new DateTime(2026, 11, 3, 13, 0, 0, DateTimeKind.Utc), OrganicPostStatus.Scheduled);

        _socialClient.RescheduleAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<OrganicPostDto>.Failure(SocialPublishing.Domain.SocialErrors.SlotNotReschedulable)));

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        await cut.Find($"[data-testid='post-card-{postId}']").TriggerEventAsync("ondragstart", new Microsoft.AspNetCore.Components.Web.DragEventArgs());
        await cut.Find("[data-testid='calendar-day-2026-11-10']").TriggerEventAsync("ondrop", new Microsoft.AspNetCore.Components.Web.DragEventArgs());

        cut.Find("[data-testid='calendar-day-2026-11-03']").QuerySelector($"[data-testid='post-card-{postId}']").Should().NotBeNull();
        cut.Find("[data-testid='social-calendar-error']").TextContent.Should().Contain("não pode ser reagendado");
    }

    /// <summary>
    /// Troca de workspace recarrega a grade sem vazar posts do cliente anterior.
    /// </summary>
    [Fact]
    public async Task Page_WhenWorkspaceChanges_ShouldReloadPostsWithoutLeak()
    {
        var workspaceA = Guid.NewGuid();
        var workspaceB = Guid.NewGuid();
        var anchor = DateOnly.FromDateTime(DateTime.UtcNow);
        var scheduledUtc = new DateTime(anchor.Year, anchor.Month, 15, 15, 0, 0, DateTimeKind.Utc);
        var postA = CreatePost(Guid.NewGuid(), workspaceA, scheduledUtc, OrganicPostStatus.Scheduled);

        _socialClient.ListPostsAsync(workspaceA, Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<OrganicPostDto>>.Success(new[] { postA })));
        _socialClient.ListPostsAsync(workspaceB, Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<OrganicPostDto>>.Success(Array.Empty<OrganicPostDto>())));

        await WorkspaceContextStateProvider.SetActiveWorkspaceAsync(workspaceA, "Cliente A");
        var cut = Render<SocialCalendarPage>();
        cut.WaitForAssertion(() => cut.FindAll($"[data-testid='post-card-{postA.Id}']").Count.Should().Be(1));

        await WorkspaceContextStateProvider.SetActiveWorkspaceAsync(workspaceB, "Cliente B");
        cut.WaitForAssertion(() => cut.FindAll($"[data-testid='post-card-{postA.Id}']").Count.Should().Be(0));
    }

    /// <summary>
    /// Botão de link de aprovação chama o cliente autenticado.
    /// </summary>
    [Fact]
    public async Task Page_CreateApprovalLink_CallsClient()
    {
        var workspaceId = Guid.NewGuid();
        _socialClient.ListPostsAsync(workspaceId, Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<OrganicPostDto>>.Success(Array.Empty<OrganicPostDto>())));
        _socialClient.CreateApprovalLinkAsync(workspaceId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Result<ApprovalLinkCreatedDto>.Success(
                new ApprovalLinkCreatedDto("plain-token", DateTime.UtcNow.AddDays(7), "/approve/plain-token")));

        await WorkspaceContextStateProvider.SetActiveWorkspaceAsync(workspaceId, "Cliente");
        var cut = Render<SocialCalendarPage>();
        cut.Find("[data-testid='calendar-create-approval-link']").Click();

        await _socialClient.Received().CreateApprovalLinkAsync(
            workspaceId,
            Arg.Any<DateTime>(),
            Arg.Any<CancellationToken>());
        cut.WaitForAssertion(() => cut.Find("[data-testid='calendar-approval-link-result']").Should().NotBeNull());
    }

    /// <summary>
    /// Link de aprovação sem CNAME usa URL absoluta com prefixo /t/{slug}.
    /// </summary>
    [Fact]
    public async Task Page_CreateApprovalLink_WithTenantSlug_BuildsAbsoluteHrefWithSlugPrefix()
    {
        var workspaceId = Guid.NewGuid();
        TenantStateProvider.SetTenant(new TenantState(
            Guid.NewGuid(),
            "Tenant QA",
            "test",
            null,
            TenantBranding.Default));

        _socialClient.ListPostsAsync(workspaceId, Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<OrganicPostDto>>.Success(Array.Empty<OrganicPostDto>())));
        _socialClient.CreateApprovalLinkAsync(workspaceId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Result<ApprovalLinkCreatedDto>.Success(
                new ApprovalLinkCreatedDto("plain-token", DateTime.UtcNow.AddDays(7), "/approve/plain-token")));

        await WorkspaceContextStateProvider.SetActiveWorkspaceAsync(workspaceId, "Cliente");
        var cut = Render<SocialCalendarPage>();
        cut.Find("[data-testid='calendar-create-approval-link']").Click();

        cut.WaitForAssertion(() =>
        {
            var anchor = cut.Find("[data-testid='calendar-approval-link-anchor']");
            var href = anchor.GetAttribute("href");
            href.Should().StartWith("http");
            href.Should().EndWith("/t/test/approve/plain-token");
        });
    }

    /// <summary>
    /// Link de aprovação com domínio CNAME usa https no host white-label sem prefixo /t.
    /// </summary>
    [Fact]
    public async Task Page_CreateApprovalLink_WithCustomDomain_BuildsHttpsHrefOnCname()
    {
        var workspaceId = Guid.NewGuid();
        TenantStateProvider.SetTenant(new TenantState(
            Guid.NewGuid(),
            "Agência WL",
            "test",
            "analytics.cliente.com.br",
            TenantBranding.Default));

        _socialClient.ListPostsAsync(workspaceId, Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<IReadOnlyList<OrganicPostDto>>.Success(Array.Empty<OrganicPostDto>())));
        _socialClient.CreateApprovalLinkAsync(workspaceId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Result<ApprovalLinkCreatedDto>.Success(
                new ApprovalLinkCreatedDto("plain-token", DateTime.UtcNow.AddDays(7), "/approve/plain-token")));

        await WorkspaceContextStateProvider.SetActiveWorkspaceAsync(workspaceId, "Cliente");
        var cut = Render<SocialCalendarPage>();
        cut.Find("[data-testid='calendar-create-approval-link']").Click();

        cut.WaitForAssertion(() =>
        {
            var anchor = cut.Find("[data-testid='calendar-approval-link-anchor']");
            anchor.GetAttribute("href").Should().Be("https://analytics.cliente.com.br/approve/plain-token");
        });
    }

    /// <summary>
    /// ChangesRequested: reenvio chama submit e atualiza selo para Aguardando aprovação.
    /// </summary>
    [Fact]
    public async Task Grid_WhenSubmitChangesRequested_ShouldCallSubmitAndUpdateCardBadge()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var scheduledUtc = new DateTime(2026, 11, 19, 13, 0, 0, DateTimeKind.Utc);
        var post = CreatePost(
            postId,
            workspaceId,
            scheduledUtc,
            OrganicPostStatus.ChangesRequested,
            clientApprovalComment: "Ajustar hashtags");
        var pending = post with { Status = OrganicPostStatus.PendingApproval };

        _socialClient.SubmitForApprovalAsync(workspaceId, postId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<OrganicPostDto>.Success(pending)));

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        cut.Find($"[data-testid='post-card-{postId}']").Click();
        await cut.Find("[data-testid='organic-post-detail-submit-for-approval']").ClickAsync();

        await _socialClient.Received(1).SubmitForApprovalAsync(workspaceId, postId, Arg.Any<CancellationToken>());

        cut.WaitForAssertion(() =>
            cut.Find($"[data-testid='post-card-{postId}'] [data-testid='organic-post-status-badge']").TextContent
                .Should().Contain("Aguardando aprovação"));
    }

    /// <summary>
    /// Rascunho: Enviar para aprovação chama só submit; o selo passa a Aguardando aprovação.
    /// </summary>
    [Fact]
    public async Task Grid_WhenSubmitDraft_ShouldCallSubmitOnlyAndUpdateCardBadge()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var scheduledUtc = new DateTime(2026, 11, 19, 13, 0, 0, DateTimeKind.Utc);
        var post = CreatePost(postId, workspaceId, scheduledUtc, OrganicPostStatus.Draft);
        var pending = post with { Status = OrganicPostStatus.PendingApproval };

        _socialClient.SubmitForApprovalAsync(workspaceId, postId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<OrganicPostDto>.Success(pending)));

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        cut.Find($"[data-testid='post-card-{postId}']").Click();
        await cut.Find("[data-testid='organic-post-detail-submit-for-approval']").ClickAsync();

        await _socialClient.Received(1).SubmitForApprovalAsync(workspaceId, postId, Arg.Any<CancellationToken>());
        await _socialClient.DidNotReceive().ApprovePostAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());

        cut.WaitForAssertion(() =>
            cut.Find($"[data-testid='post-card-{postId}'] [data-testid='organic-post-status-badge']").TextContent
                .Should().Contain("Aguardando aprovação"));
    }

    /// <summary>
    /// Falha no submit não chama approve e mantém status Rascunho.
    /// </summary>
    [Fact]
    public async Task Grid_WhenApproveDraftSubmitFails_ShouldNotCallApproveAndShowError()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = CreatePost(postId, workspaceId, new DateTime(2026, 11, 19, 13, 0, 0, DateTimeKind.Utc), OrganicPostStatus.Draft);

        _socialClient.SubmitForApprovalAsync(workspaceId, postId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<OrganicPostDto>.Failure(SocialPublishing.Domain.SocialErrors.InvalidTransition)));

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        cut.Find($"[data-testid='post-card-{postId}']").Click();
        await cut.Find("[data-testid='organic-post-detail-submit-for-approval']").ClickAsync();

        await _socialClient.DidNotReceive().ApprovePostAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        cut.Find("[data-testid='organic-post-detail-error']").Should().NotBeNull();
        cut.Find($"[data-testid='post-card-{postId}'] [data-testid='organic-post-status-badge']").TextContent.Should().Contain("Rascunho");
    }

    /// <summary>
    /// Post já em PendingApproval: Aprovar chama só approve.
    /// </summary>
    [Fact]
    public async Task Grid_WhenApprovePendingApproval_ShouldCallApproveOnly()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = CreatePost(postId, workspaceId, new DateTime(2026, 11, 19, 13, 0, 0, DateTimeKind.Utc), OrganicPostStatus.PendingApproval);
        var approved = post with { Status = OrganicPostStatus.Approved };

        _socialClient.ApprovePostAsync(workspaceId, postId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<OrganicPostDto>.Success(approved)));

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        cut.Find($"[data-testid='post-card-{postId}']").Click();
        await cut.Find("[data-testid='organic-post-detail-approve']").ClickAsync();

        await _socialClient.DidNotReceive().SubmitForApprovalAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _socialClient.Received(1).ApprovePostAsync(workspaceId, postId, Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Post agendado, aprovado ou publicado não exibe botão Aprovar no detalhe.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostStatus.Approved)]
    [InlineData(OrganicPostStatus.Scheduled)]
    [InlineData(OrganicPostStatus.Published)]
    public void Grid_WhenDetailOpened_ForNonApprovableStatus_ShouldNotShowApproveButton(OrganicPostStatus status)
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = CreatePost(postId, workspaceId, new DateTime(2026, 11, 19, 13, 0, 0, DateTimeKind.Utc), status);

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        cut.Find($"[data-testid='post-card-{postId}']").Click();
        cut.FindAll("[data-testid='organic-post-detail-approve']").Count.Should().Be(0);
    }

    /// <summary>
    /// Post aprovado: Agendar publicação chama SchedulePostAsync e o selo passa a Agendado.
    /// </summary>
    [Fact]
    public async Task Grid_WhenScheduleApproved_ShouldCallScheduleAndUpdateCardBadge()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var scheduledUtc = new DateTime(2026, 11, 19, 13, 0, 0, DateTimeKind.Utc);
        var post = CreatePost(postId, workspaceId, scheduledUtc, OrganicPostStatus.Approved);
        var scheduled = post with { Status = OrganicPostStatus.Scheduled };

        _socialClient.SchedulePostAsync(workspaceId, postId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<OrganicPostDto>.Success(scheduled)));

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        cut.Find($"[data-testid='post-card-{postId}']").Click();
        await cut.Find("[data-testid='organic-post-detail-schedule']").ClickAsync();

        await _socialClient.Received(1).SchedulePostAsync(workspaceId, postId, Arg.Any<CancellationToken>());
        cut.WaitForAssertion(() =>
            cut.Find($"[data-testid='post-card-{postId}'] [data-testid='organic-post-status-badge']").TextContent
                .Should().Contain("Agendado"));
    }

    /// <summary>
    /// Falha ao agendar exibe erro e mantém selo Aprovado com botão visível.
    /// </summary>
    [Fact]
    public async Task Grid_WhenScheduleFails_ShouldShowErrorAndKeepApprovedBadge()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = CreatePost(postId, workspaceId, new DateTime(2026, 11, 19, 13, 0, 0, DateTimeKind.Utc), OrganicPostStatus.Approved);

        _socialClient.SchedulePostAsync(workspaceId, postId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<OrganicPostDto>.Failure(SocialPublishing.Domain.SocialErrors.InvalidTransition)));

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        cut.Find($"[data-testid='post-card-{postId}']").Click();
        await cut.Find("[data-testid='organic-post-detail-schedule']").ClickAsync();

        cut.Find("[data-testid='organic-post-detail-error']").Should().NotBeNull();
        cut.Find($"[data-testid='post-card-{postId}'] [data-testid='organic-post-status-badge']").TextContent.Should().Contain("Aprovado");
        cut.FindAll("[data-testid='organic-post-detail-schedule']").Count.Should().Be(1);
    }

    /// <summary>
    /// Status que não são Approved não exibem botão Agendar publicação no detalhe.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostStatus.Draft)]
    [InlineData(OrganicPostStatus.PendingApproval)]
    [InlineData(OrganicPostStatus.Scheduled)]
    [InlineData(OrganicPostStatus.Published)]
    public void Grid_WhenDetailOpened_ForNonSchedulableStatus_ShouldNotShowScheduleButton(OrganicPostStatus status)
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = CreatePost(postId, workspaceId, new DateTime(2026, 11, 19, 13, 0, 0, DateTimeKind.Utc), status);

        var cut = Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));

        cut.Find($"[data-testid='post-card-{postId}']").Click();
        cut.FindAll("[data-testid='organic-post-detail-schedule']").Count.Should().Be(0);
    }

    /// <summary>
    /// Card aprovado em formato de imagem mostra gerar imagem; Draft não mostra.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostFormat.FeedImage)]
    [InlineData(OrganicPostFormat.FeedCarousel)]
    [InlineData(OrganicPostFormat.StoryImage)]
    public void Grid_ApprovedImageCard_ShouldShowGenerateImageButton(OrganicPostFormat format)
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = CreatePost(postId, workspaceId, new DateTime(2026, 11, 19, 13, 0, 0, DateTimeKind.Utc), OrganicPostStatus.Approved, format: format);

        var cut = RenderGrid(workspaceId, post);

        cut.Find($"[data-testid='post-card-generate-image-{postId}']").Should().NotBeNull();
        cut.FindAll($"[data-testid='post-card-generate-video-{postId}']").Count.Should().Be(0);
    }

    /// <summary>
    /// Card aprovado em formato de vídeo mostra gerar vídeo.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostFormat.Reel)]
    [InlineData(OrganicPostFormat.TikTokVideo)]
    [InlineData(OrganicPostFormat.StoryVideo)]
    public void Grid_ApprovedVideoCard_ShouldShowGenerateVideoButton(OrganicPostFormat format)
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = CreatePost(postId, workspaceId, new DateTime(2026, 11, 19, 13, 0, 0, DateTimeKind.Utc), OrganicPostStatus.Approved, format: format);

        var cut = RenderGrid(workspaceId, post);

        cut.Find($"[data-testid='post-card-generate-video-{postId}']").Should().NotBeNull();
        cut.FindAll($"[data-testid='post-card-generate-image-{postId}']").Count.Should().Be(0);
    }

    /// <summary>
    /// Card em rascunho não mostra geração.
    /// </summary>
    [Fact]
    public void Grid_DraftCard_ShouldNotShowGenerationButtons()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = CreatePost(postId, workspaceId, new DateTime(2026, 11, 19, 13, 0, 0, DateTimeKind.Utc), OrganicPostStatus.Draft);

        var cut = RenderGrid(workspaceId, post);

        cut.FindAll($"[data-testid='post-card-generate-image-{postId}']").Count.Should().Be(0);
        cut.FindAll($"[data-testid='post-card-generate-video-{postId}']").Count.Should().Be(0);
    }

    /// <summary>
    /// Clique em gerar no card dispara o job, mostra Running e não abre o detalhe.
    /// </summary>
    [Fact]
    public async Task Grid_GenerateImageOnCard_ShouldShowRunningWithoutOpeningDetail()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = CreatePost(postId, workspaceId, new DateTime(2026, 11, 19, 13, 0, 0, DateTimeKind.Utc), OrganicPostStatus.Approved);
        var pending = new TaskCompletionSource<Result<OrganicPostDto>>();
        _socialClient.GeneratePostImageAsync(workspaceId, postId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(pending.Task);

        var cut = RenderGrid(workspaceId, post);
        var click = cut.Find($"[data-testid='post-card-generate-image-{postId}']")
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.WaitForAssertion(() =>
            cut.Find($"[data-testid='post-card-generation-running-{postId}']").TextContent.Should().Contain("Running"));
        cut.FindAll("[data-testid='organic-post-detail-dialog']").Count.Should().Be(0);

        pending.SetResult(Result<OrganicPostDto>.Success(post));
        await click;
        await _socialClient.Received(1).GeneratePostImageAsync(workspaceId, postId, Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Falha de geração no card mostra o código estável.
    /// </summary>
    [Fact]
    public async Task Grid_GenerateImageOnCard_WhenFailed_ShouldShowStableErrorCode()
    {
        var workspaceId = Guid.NewGuid();
        var postId = Guid.NewGuid();
        var post = CreatePost(postId, workspaceId, new DateTime(2026, 11, 19, 13, 0, 0, DateTimeKind.Utc), OrganicPostStatus.Approved);
        _socialClient.GeneratePostImageAsync(workspaceId, postId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<OrganicPostDto>.Failure(SocialPublishing.Domain.SocialErrors.ImageGenerationFailed)));

        var cut = RenderGrid(workspaceId, post);
        await cut.Find($"[data-testid='post-card-generate-image-{postId}']")
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.Find("[data-testid='social-calendar-error']").TextContent.Should().Contain("Social.ImageGenerationFailed");
        cut.FindAll("[data-testid='organic-post-detail-dialog']").Count.Should().Be(0);
    }

    /// <summary>
    /// Sem workspace selecionado exibe alerta orientando seleção na barra lateral.
    /// </summary>
    [Fact]
    public void Page_WhenNoWorkspace_ShouldShowSelectWorkspaceAlert()
    {
        WorkspaceContextStateProvider.Clear();
        var cut = Render<SocialCalendarPage>();
        cut.Find("[data-testid='social-calendar-select-workspace']").Should().NotBeNull();
    }

    private static OrganicPostDto CreatePost(
        Guid id,
        Guid workspaceId,
        DateTime scheduledAtUtc,
        OrganicPostStatus status,
        string? caption = null,
        string? clientApprovalComment = null,
        OrganicPostFormat format = OrganicPostFormat.FeedImage) =>
        new(
            id,
            workspaceId,
            Guid.NewGuid(),
            format == OrganicPostFormat.TikTokVideo ? OrganicPlatform.TikTok : OrganicPlatform.Instagram,
            format,
            ContentPillar.Authority,
            caption ?? "Legenda de teste",
            scheduledAtUtc,
            status,
            clientApprovalComment);

    private IRenderedComponent<SocialCalendarGrid> RenderGrid(Guid workspaceId, OrganicPostDto post) =>
        Render<SocialCalendarGrid>(p => p
            .Add(x => x.WorkspaceId, workspaceId)
            .Add(x => x.View, SocialCalendarView.Month)
            .Add(x => x.AnchorDate, new DateOnly(2026, 11, 1))
            .Add(x => x.TimeZone, TimeZoneId)
            .Add(x => x.Posts, new[] { post }));
}
