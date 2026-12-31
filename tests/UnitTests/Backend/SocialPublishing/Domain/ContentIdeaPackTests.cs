using FluentAssertions;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Domain;

/// <summary>
/// Testes do agregado <see cref="ContentIdeaPack"/>.
/// </summary>
public sealed class ContentIdeaPackTests
{
    /// <summary>
    /// Pacote proposto nasce em Proposed com ideias não dropadas.
    /// </summary>
    [Fact]
    public void CreateProposed_ComIdeias_DeveNascerProposed()
    {
        var idea = ContentIdea.Create(
            new DateOnly(2026, 11, 3),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Gancho",
            "Ângulo",
            "CTA",
            Guid.NewGuid(),
            "plan.d30.0",
            "Direção",
            scenes: null,
            slides: null,
            forbiddenTerms: []).Value;

        var result = ContentIdeaPack.CreateProposed(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            idea.StrategyProposalId,
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            "America/Sao_Paulo",
            postsPerWeek: 5,
            [idea]);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(ContentIdeaPackStatus.Proposed);
        result.Value.Ideas.Should().ContainSingle();
        result.Value.Ideas[0].Dropped.Should().BeFalse();
    }

    /// <summary>
    /// Pacote sem ideia deve ser recusado.
    /// </summary>
    [Fact]
    public void CreateProposed_SemIdeias_DeveRetornarIdeaPackInvalid()
    {
        var result = ContentIdeaPack.CreateProposed(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            "America/Sao_Paulo",
            5,
            []);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
    }

    /// <summary>
    /// Revisão de gancho em Proposed deve persistir o novo texto.
    /// </summary>
    [Fact]
    public void ReviseIdea_EmProposed_DeveAtualizarGancho()
    {
        var pack = CreatePack();
        var ideaId = pack.Ideas[0].Id;

        var result = pack.ReviseIdea(
            ideaId,
            "Novo gancho",
            "Ângulo",
            "CTA",
            "Direção nova",
            scenes: null,
            slides: null,
            forbiddenTerms: []);

        result.IsSuccess.Should().BeTrue();
        pack.Ideas[0].Hook.Should().Be("Novo gancho");
        pack.Ideas[0].VisualDirection.Should().Be("Direção nova");
        pack.Status.Should().Be(ContentIdeaPackStatus.Proposed);
    }

    /// <summary>
    /// Editar pacote aprovado deve falhar com transição inválida.
    /// </summary>
    [Fact]
    public void ReviseIdea_EmApproved_DeveRetornarInvalidTransition()
    {
        var pack = CreateApprovedPack();

        var result = pack.ReviseIdea(
            pack.Ideas[0].Id,
            "Outro gancho",
            "Ângulo",
            "CTA",
            "Direção",
            scenes: null,
            slides: null,
            forbiddenTerms: []);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.InvalidTransition.Code);
        pack.Ideas[0].Hook.Should().Be("Gancho");
    }

    /// <summary>
    /// Termo proibido na revisão deve recusar e manter o texto anterior.
    /// </summary>
    [Fact]
    public void ReviseIdea_ComTermoProibido_DeveRetornarIdeaPackInvalid()
    {
        var pack = CreatePack();

        var result = pack.ReviseIdea(
            pack.Ideas[0].Id,
            "Gancho milagroso",
            "Ângulo",
            "CTA",
            "Direção",
            scenes: null,
            slides: null,
            forbiddenTerms: ["milagroso"]);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
        pack.Ideas[0].Hook.Should().Be("Gancho");
    }

    /// <summary>
    /// Drop em Proposed marca a ideia sem removê-la.
    /// </summary>
    [Fact]
    public void DropIdea_EmProposed_DeveMarcarDropped()
    {
        var pack = CreatePack();

        var result = pack.DropIdea(pack.Ideas[0].Id);

        result.IsSuccess.Should().BeTrue();
        pack.Ideas[0].Dropped.Should().BeTrue();
    }

    /// <summary>
    /// Envio sem ideia restante deve falhar.
    /// </summary>
    [Fact]
    public void SubmitForApproval_PacoteVazio_DeveRetornarIdeaPackInvalid()
    {
        var pack = CreatePack();
        pack.DropIdea(pack.Ideas[0].Id).IsSuccess.Should().BeTrue();

        var result = pack.SubmitForApproval();

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
        pack.Status.Should().Be(ContentIdeaPackStatus.Proposed);
    }

    /// <summary>
    /// Envio com ideia ativa leva o pacote a PendingApproval.
    /// </summary>
    [Fact]
    public void SubmitForApproval_ComIdeiaAtiva_DeveIrParaPendingApproval()
    {
        var pack = CreatePack();

        var result = pack.SubmitForApproval();

        result.IsSuccess.Should().BeTrue();
        pack.Status.Should().Be(ContentIdeaPackStatus.PendingApproval);
    }

    /// <summary>
    /// Recusa sem comentário deve falhar.
    /// </summary>
    [Fact]
    public void Reject_SemComentario_DeveRetornarApprovalCommentRequired()
    {
        var pack = CreatePendingPack();

        var result = pack.Reject("  ");

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.ApprovalCommentRequired.Code);
        pack.Status.Should().Be(ContentIdeaPackStatus.PendingApproval);
    }

    /// <summary>
    /// Pedido de ajuste devolve o pacote à agência.
    /// </summary>
    [Fact]
    public void RequestChanges_ComComentario_DeveIrParaChangesRequested()
    {
        var pack = CreatePendingPack();

        var result = pack.RequestChanges("Trocar o gancho");

        result.IsSuccess.Should().BeTrue();
        pack.Status.Should().Be(ContentIdeaPackStatus.ChangesRequested);
        pack.ClientApprovalComment.Should().Be("Trocar o gancho");
    }

    /// <summary>
    /// Aprovação leva o pacote a Approved.
    /// </summary>
    [Fact]
    public void Approve_EmPendingApproval_DeveIrParaApproved()
    {
        var pack = CreatePendingPack();

        var result = pack.Approve();

        result.IsSuccess.Should().BeTrue();
        pack.Status.Should().Be(ContentIdeaPackStatus.Approved);
    }

    /// <summary>
    /// Reenvio após ajuste volta para PendingApproval.
    /// </summary>
    [Fact]
    public void SubmitForApproval_AposChangesRequested_DeveVoltarParaPendingApproval()
    {
        var pack = CreatePendingPack();
        pack.RequestChanges("Ajustar CTA").IsSuccess.Should().BeTrue();

        var result = pack.SubmitForApproval();

        result.IsSuccess.Should().BeTrue();
        pack.Status.Should().Be(ContentIdeaPackStatus.PendingApproval);
    }

    private static ContentIdeaPack CreatePack()
    {
        var idea = ContentIdea.Create(
            new DateOnly(2026, 11, 3),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Gancho",
            "Ângulo",
            "CTA",
            Guid.NewGuid(),
            "plan.d30.0",
            "Direção",
            scenes: null,
            slides: null,
            forbiddenTerms: []).Value;

        return ContentIdeaPack.CreateProposed(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            idea.StrategyProposalId,
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            "America/Sao_Paulo",
            postsPerWeek: 5,
            [idea]).Value;
    }

    private static ContentIdeaPack CreatePendingPack()
    {
        var pack = CreatePack();
        pack.SubmitForApproval().IsSuccess.Should().BeTrue();
        return pack;
    }

    private static ContentIdeaPack CreateApprovedPack()
    {
        var pack = CreatePendingPack();
        pack.Approve().IsSuccess.Should().BeTrue();
        return pack;
    }
}
