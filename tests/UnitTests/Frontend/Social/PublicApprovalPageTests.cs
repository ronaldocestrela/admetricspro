using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using SocialPublishing.Application.Approvals;
using SocialPublishing.Application.Approvals.DTOs;
using SocialPublishing.Application.Ideation;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;
using UnitTests.Frontend.Common;
using WebApp.Components.Social;
using WebApp.Services.Social;
using Xunit;

namespace UnitTests.Frontend.Social;

/// <summary>
/// Testes bUnit de <see cref="PublicApprovalPage"/> (Subfase 5.3.4).
/// </summary>
public sealed class PublicApprovalPageTests : BunitTestBase
{
    private readonly IPublicSocialApprovalClient _client = Substitute.For<IPublicSocialApprovalClient>();

    /// <summary>
    /// Registra mock do cliente público.
    /// </summary>
    public PublicApprovalPageTests()
    {
        Services.AddSingleton(_client);
    }

    /// <summary>
    /// Aplica CSS variable de branding e não renderiza chrome de login.
    /// </summary>
    [Fact]
    public void Page_WithBoard_AppliesBrandingAndNoLoginChrome()
    {
        var postId = Guid.NewGuid();
        _client.GetBoardAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(
                Result<PublicApprovalBoardDto>.Success(new PublicApprovalBoardDto(
                new[]
                {
                    new PublicApprovalPostDto(
                        postId,
                        "Legenda teste",
                        OrganicPlatform.Instagram,
                        OrganicPostFormat.FeedImage,
                        ContentPillar.Authority,
                        DateTime.UtcNow),
                },
                "#ABCDEF",
                "https://logo.test/logo.png",
                "Agência QA")));

        var cut = Render<PublicApprovalPage>(p => p.Add(x => x.Token, "token"));

        cut.Find("[data-testid='public-approval-content']").GetAttribute("style")
            .Should().Contain("--tenant-primary: #ABCDEF");
        cut.Markup.Should().NotContain("TenantLogin");
        cut.Markup.Should().NotContain("AdMetricsPro");
    }

    /// <summary>
    /// Botão aprovar envia ids selecionados.
    /// </summary>
    [Fact]
    public async Task Page_Approve_SendsSelectedPostIds()
    {
        var postId = Guid.NewGuid();
        _client.GetBoardAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(
                Result<PublicApprovalBoardDto>.Success(new PublicApprovalBoardDto(
                new[]
                {
                    new PublicApprovalPostDto(
                        postId,
                        "Legenda",
                        OrganicPlatform.Instagram,
                        OrganicPostFormat.FeedImage,
                        ContentPillar.Authority,
                        DateTime.UtcNow),
                },
                "#111111",
                null,
                "Agência")));

        _client.SubmitDecisionAsync(
                Arg.Any<string>(),
                Arg.Any<IReadOnlyList<Guid>>(),
                PublicApprovalDecision.Approve,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var cut = Render<PublicApprovalPage>(p => p.Add(x => x.Token, "abc"));
        cut.WaitForAssertion(() => cut.Find("[data-testid='public-approval-approve']").Should().NotBeNull());

        await cut.Find("[data-testid='public-approval-approve']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await cut.InvokeAsync(() => Task.Delay(300));

        await _client.Received(1).SubmitDecisionAsync(
            Arg.Any<string>(),
            Arg.Is<IReadOnlyList<Guid>>(ids => ids.Contains(postId)),
            PublicApprovalDecision.Approve,
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Falha de carregamento mostra estado genérico indisponível.
    /// </summary>
    [Fact]
    public void Page_NotFound_ShowsGenericUnavailableState()
    {
        _client.GetBoardAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Result<PublicApprovalBoardDto>.Failure(SocialErrors.ApprovalTokenInvalid));

        var cut = Render<PublicApprovalPage>(p => p.Add(x => x.Token, "missing"));

        cut.Find("[data-testid='public-approval-unavailable']").Should().NotBeNull();
        cut.Markup.Should().Contain("Link indisponível");
    }

    /// <summary>
    /// Quadro sem posts exibe estado vazio e oculta ações.
    /// </summary>
    [Fact]
    public void Page_WithEmptyBoard_ShowsEmptyStateAndHidesActions()
    {
        _client.GetBoardAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(
                Result<PublicApprovalBoardDto>.Success(new PublicApprovalBoardDto(
                    Array.Empty<PublicApprovalPostDto>(),
                    "#222222",
                    null,
                    "Agência")));

        var cut = Render<PublicApprovalPage>(p => p.Add(x => x.Token, "token"));

        cut.Find("[data-testid='public-approval-empty']").Should().NotBeNull();
        cut.FindAll("[data-testid='public-approval-approve']").Count.Should().Be(0);
        cut.FindAll("[data-testid='public-approval-request-changes']").Count.Should().Be(0);
    }

    /// <summary>
    /// Primeiro clique em solicitar alterações só revela o comentário; não chama a API.
    /// </summary>
    [Fact]
    public async Task Page_RequestChanges_FirstClick_ShowsCommentOnly()
    {
        var postId = Guid.NewGuid();
        _client.GetBoardAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(
                Result<PublicApprovalBoardDto>.Success(new PublicApprovalBoardDto(
                new[]
                {
                    new PublicApprovalPostDto(
                        postId,
                        "Legenda",
                        OrganicPlatform.Instagram,
                        OrganicPostFormat.FeedImage,
                        ContentPillar.Authority,
                        DateTime.UtcNow),
                },
                "#111111",
                null,
                "Agência")));

        var cut = Render<PublicApprovalPage>(p => p.Add(x => x.Token, "abc"));
        cut.WaitForAssertion(() => cut.Find("[data-testid='public-approval-request-changes']").Should().NotBeNull());

        await cut.Find("[data-testid='public-approval-request-changes']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.Find("[data-testid='public-approval-comment']").Should().NotBeNull();
        await _client.DidNotReceive().SubmitDecisionAsync(
            Arg.Any<string>(),
            Arg.Any<IReadOnlyList<Guid>>(),
            Arg.Any<PublicApprovalDecision>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Quadro com pacote mostra ideias sem custo, prompt ou modelo.
    /// </summary>
    [Fact]
    public void Page_WithIdeaPack_ShowsIdeasWithoutInternalCost()
    {
        var pack = SamplePublicPack();
        _client.GetBoardAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Result<PublicApprovalBoardDto>.Success(new PublicApprovalBoardDto(
                Array.Empty<PublicApprovalPostDto>(),
                "#111111",
                null,
                "Agência",
                [pack])));

        var cut = Render<PublicApprovalPage>(p => p.Add(x => x.Token, "token"));

        cut.Find($"[data-testid='public-approval-idea-pack-{pack.Id}']").Should().NotBeNull();
        cut.Markup.Should().Contain("O erro que esvazia o funil");
        cut.Markup.Should().NotContain("custo");
        cut.Markup.Should().NotContain("prompt");
        cut.Markup.Should().NotContain("modelo");
        cut.FindAll("[data-testid='public-approval-empty']").Count.Should().Be(0);
    }

    /// <summary>
    /// Aprovar o pacote envia a decisão do pacote inteiro.
    /// </summary>
    [Fact]
    public async Task Page_ApproveIdeaPack_SendsPackDecision()
    {
        var pack = SamplePublicPack();
        _client.GetBoardAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Result<PublicApprovalBoardDto>.Success(new PublicApprovalBoardDto(
                Array.Empty<PublicApprovalPostDto>(),
                "#111111",
                null,
                "Agência",
                [pack])));
        _client.SubmitIdeaPackDecisionAsync(
                Arg.Any<string>(),
                pack.Id,
                IdeaPackDecision.Approve,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(Result<IdeaPackMutationDto>.Success(new IdeaPackMutationDto(pack.Id, ContentIdeaPackStatus.Approved)));

        var cut = Render<PublicApprovalPage>(p => p.Add(x => x.Token, "abc"));
        await cut.Find($"[data-testid='public-approval-idea-pack-approve-{pack.Id}']")
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await _client.Received(1).SubmitIdeaPackDecisionAsync(
            "abc",
            pack.Id,
            IdeaPackDecision.Approve,
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Recusar o pacote exige comentário.
    /// </summary>
    [Fact]
    public async Task Page_RejectIdeaPack_RequiresComment()
    {
        var pack = SamplePublicPack();
        _client.GetBoardAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Result<PublicApprovalBoardDto>.Success(new PublicApprovalBoardDto(
                Array.Empty<PublicApprovalPostDto>(),
                "#111111",
                null,
                "Agência",
                [pack])));

        var cut = Render<PublicApprovalPage>(p => p.Add(x => x.Token, "abc"));
        await cut.Find($"[data-testid='public-approval-idea-pack-reject-{pack.Id}']")
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.Find($"[data-testid='public-approval-idea-pack-comment-{pack.Id}']").Should().NotBeNull();
        await _client.DidNotReceive().SubmitIdeaPackDecisionAsync(
            Arg.Any<string>(),
            Arg.Any<Guid>(),
            Arg.Any<IdeaPackDecision>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Pedido de ajuste do pacote exige comentário e envia RequestChanges.
    /// </summary>
    [Fact]
    public async Task Page_RequestIdeaPackChanges_SendsComment()
    {
        var pack = SamplePublicPack();
        _client.GetBoardAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Result<PublicApprovalBoardDto>.Success(new PublicApprovalBoardDto(
                Array.Empty<PublicApprovalPostDto>(),
                "#111111",
                null,
                "Agência",
                [pack])));
        _client.SubmitIdeaPackDecisionAsync(
                Arg.Any<string>(),
                pack.Id,
                IdeaPackDecision.RequestChanges,
                "Ajustar o gancho",
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(Result<IdeaPackMutationDto>.Success(new IdeaPackMutationDto(pack.Id, ContentIdeaPackStatus.ChangesRequested)));

        var cut = Render<PublicApprovalPage>(p => p.Add(x => x.Token, "abc"));
        await cut.Find($"[data-testid='public-approval-idea-pack-changes-{pack.Id}']")
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await cut.Find($"[data-testid='public-approval-idea-pack-comment-{pack.Id}']").ChangeAsync("Ajustar o gancho");
        await cut.Find($"[data-testid='public-approval-idea-pack-changes-{pack.Id}']")
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await _client.Received(1).SubmitIdeaPackDecisionAsync(
            "abc",
            pack.Id,
            IdeaPackDecision.RequestChanges,
            "Ajustar o gancho",
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    private static PublicIdeaPackDto SamplePublicPack() =>
        new(
            Guid.NewGuid(),
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            [
                new PublicIdeaDto(
                    Guid.NewGuid(),
                    new DateOnly(2026, 11, 2),
                    OrganicPlatform.Instagram,
                    OrganicPostFormat.FeedImage,
                    ContentPillar.Authority,
                    "O erro que esvazia o funil",
                    "Diagnóstico em 3 passos",
                    "Salve este post",
                    "Produto em fundo claro",
                    [],
                    [])
            ]);
}
