using Agents.Domain;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;

namespace UnitTests.Backend.Agents.Domain;

/// <summary>
/// Testes unitários da versão, da substituição e da decisão de <see cref="AgentProposal"/>.
/// </summary>
public sealed class AgentProposalTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid RunId = Guid.Parse("a1b2c3d4-e5f6-7890-abcd-ef1234567890");
    private static readonly Guid DecidedByUserId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly DateTime DecidedAtUtc = new(2026, 12, 16, 21, 0, 0, DateTimeKind.Utc);
    private const string PayloadJson = "{\"opaque\":true}";

    /// <summary>
    /// Valida que a primeira proposta nasce na versão 1, pendente, com payload opaco e corrida ligados.
    /// </summary>
    [Fact]
    public void Create_ComDadosValidos_DeveNascerNaVersao1Pendente()
    {
        var result = AgentProposal.Create(WorkspaceId, AgentKind.Geo, RunId, PayloadJson);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().NotBe(Guid.Empty);
        result.Value.WorkspaceId.Should().Be(WorkspaceId);
        result.Value.Kind.Should().Be(AgentKind.Geo);
        result.Value.RunId.Should().Be(RunId);
        result.Value.PayloadJson.Should().Be(PayloadJson);
        result.Value.Version.Should().Be(1);
        result.Value.Status.Should().Be(ProposalStatus.PendingApproval);
        result.Value.Decision.Should().BeNull();
    }

    /// <summary>
    /// Valida que o payload vazio permanece opaco e não é recusado nesta fase.
    /// </summary>
    [Fact]
    public void Create_ComPayloadVazio_DeveAceitarStringOpaca()
    {
        var result = AgentProposal.Create(WorkspaceId, AgentKind.Seo, RunId, string.Empty);

        result.IsSuccess.Should().BeTrue();
        result.Value.PayloadJson.Should().BeEmpty();
        result.Value.Status.Should().Be(ProposalStatus.PendingApproval);
    }

    /// <summary>
    /// Valida que workspace vazio recusa a criação da proposta.
    /// </summary>
    [Fact]
    public void Create_ComWorkspaceVazio_DeveRetornarWorkspaceRequired()
    {
        var result = AgentProposal.Create(Guid.Empty, AgentKind.Seo, RunId, PayloadJson);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Valida que substituir uma proposta pendente incrementa a versão e marca a anterior.
    /// </summary>
    [Fact]
    public void Supersede_APartirDePendingApproval_DeveIncrementarVersaoEMarcarAnterior()
    {
        var current = CreateProposal();
        const string nextPayload = "{\"v\":2}";

        var result = current.Supersede(nextPayload);

        result.IsSuccess.Should().BeTrue();
        current.Status.Should().Be(ProposalStatus.Superseded);
        current.Version.Should().Be(1);
        result.Value.Id.Should().NotBe(current.Id);
        result.Value.Version.Should().Be(2);
        result.Value.Status.Should().Be(ProposalStatus.PendingApproval);
        result.Value.WorkspaceId.Should().Be(current.WorkspaceId);
        result.Value.Kind.Should().Be(current.Kind);
        result.Value.RunId.Should().Be(current.RunId);
        result.Value.PayloadJson.Should().Be(nextPayload);
        result.Value.Decision.Should().BeNull();
    }

    /// <summary>
    /// Valida que substituir uma proposta aprovada conserva a decisão da anterior.
    /// </summary>
    [Fact]
    public void Supersede_APartirDeApproved_DeveMarcarAnteriorEAbrirNovaPendente()
    {
        var current = CreateProposal();
        current.Approve(DecidedByUserId, DecidedAtUtc, "segue").IsSuccess.Should().BeTrue();

        var result = current.Supersede(PayloadJson);

        result.IsSuccess.Should().BeTrue();
        current.Status.Should().Be(ProposalStatus.Superseded);
        current.Decision.Should().NotBeNull();
        current.Decision!.Comment.Should().Be("segue");
        result.Value.Version.Should().Be(2);
        result.Value.Status.Should().Be(ProposalStatus.PendingApproval);
        result.Value.WorkspaceId.Should().Be(WorkspaceId);
        result.Value.Kind.Should().Be(AgentKind.SocialIdeation);
        result.Value.Decision.Should().BeNull();
    }

    /// <summary>
    /// Valida que substituir proposta já substituída ou recusada não cria sucessora.
    /// </summary>
    [Theory]
    [InlineData(ProposalStatus.Superseded)]
    [InlineData(ProposalStatus.Rejected)]
    public void Supersede_ForaDePendingOuApproved_DeveRetornarProposalSuperseded(ProposalStatus status)
    {
        var current = ProposalIn(status);
        var version = current.Version;

        var result = current.Supersede("{\"nao\":true}");

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalSuperseded.Code);
        result.Error.Type.Should().Be(ErrorType.Conflict);
        current.Status.Should().Be(status);
        current.Version.Should().Be(version);
    }

    /// <summary>
    /// Valida que aprovar uma proposta pendente grava a decisão e muda o status.
    /// </summary>
    [Fact]
    public void Approve_EmPendingApproval_DeveGravarDecisao()
    {
        var proposal = CreateProposal();

        var result = proposal.Approve(DecidedByUserId, DecidedAtUtc, "pode seguir");

        result.IsSuccess.Should().BeTrue();
        proposal.Status.Should().Be(ProposalStatus.Approved);
        result.Value.Id.Should().NotBe(Guid.Empty);
        result.Value.ProposalId.Should().Be(proposal.Id);
        result.Value.DecidedByUserId.Should().Be(DecidedByUserId);
        result.Value.DecidedAtUtc.Should().Be(DecidedAtUtc);
        result.Value.Comment.Should().Be("pode seguir");
        proposal.Decision.Should().BeSameAs(result.Value);
    }

    /// <summary>
    /// Valida que recusar uma proposta pendente grava a decisão com o comentário aparado.
    /// </summary>
    [Fact]
    public void Reject_EmPendingApproval_DeveGravarDecisaoComComentarioAparado()
    {
        var proposal = CreateProposal();

        var result = proposal.Reject(DecidedByUserId, DecidedAtUtc, "  fora do briefing  ");

        result.IsSuccess.Should().BeTrue();
        proposal.Status.Should().Be(ProposalStatus.Rejected);
        result.Value.ProposalId.Should().Be(proposal.Id);
        result.Value.DecidedByUserId.Should().Be(DecidedByUserId);
        result.Value.DecidedAtUtc.Should().Be(DecidedAtUtc);
        result.Value.Comment.Should().Be("fora do briefing");
        proposal.Decision.Should().BeSameAs(result.Value);
    }

    /// <summary>
    /// Valida que recusar sem comentário útil permanece pendente.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Reject_SemComentario_DeveRetornarRejectCommentRequired(string? comment)
    {
        var proposal = CreateProposal();

        var result = proposal.Reject(DecidedByUserId, DecidedAtUtc, comment);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.RejectCommentRequired.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
        proposal.Status.Should().Be(ProposalStatus.PendingApproval);
        proposal.Decision.Should().BeNull();
    }

    /// <summary>
    /// Valida que comentário acima do teto da coluna não grava decisão.
    /// </summary>
    [Fact]
    public void Approve_ComComentarioAcimaDoTeto_DeveRetornarDecisionCommentInvalid()
    {
        var proposal = CreateProposal();
        var comment = new string('a', 2001);

        var result = proposal.Approve(DecidedByUserId, DecidedAtUtc, comment);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DecisionCommentInvalid.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
        proposal.Status.Should().Be(ProposalStatus.PendingApproval);
        proposal.Decision.Should().BeNull();
    }

    /// <summary>
    /// Valida que recusar com comentário acima do teto não grava decisão.
    /// </summary>
    [Fact]
    public void Reject_ComComentarioAcimaDoTeto_DeveRetornarDecisionCommentInvalid()
    {
        var proposal = CreateProposal();
        var comment = new string('b', 2001);

        var result = proposal.Reject(DecidedByUserId, DecidedAtUtc, comment);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DecisionCommentInvalid.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
        proposal.Status.Should().Be(ProposalStatus.PendingApproval);
        proposal.Decision.Should().BeNull();
    }

    /// <summary>
    /// Valida que aprovar apara o comentário opcional e aceita ausência de texto.
    /// </summary>
    [Fact]
    public void Approve_ComComentarioOpcional_DeveApararOuAceitarAusencia()
    {
        var withComment = CreateProposal();
        var withoutComment = CreateProposal();

        var trimmed = withComment.Approve(DecidedByUserId, DecidedAtUtc, "  segue  ");
        var omitted = withoutComment.Approve(DecidedByUserId, DecidedAtUtc, "   ");

        trimmed.IsSuccess.Should().BeTrue();
        trimmed.Value.Comment.Should().Be("segue");
        omitted.IsSuccess.Should().BeTrue();
        omitted.Value.Comment.Should().BeNull();
        withoutComment.Status.Should().Be(ProposalStatus.Approved);
    }

    /// <summary>
    /// Valida que aprovar fora de <see cref="ProposalStatus.PendingApproval"/> não troca o status.
    /// </summary>
    [Theory]
    [InlineData(ProposalStatus.Approved)]
    [InlineData(ProposalStatus.Rejected)]
    [InlineData(ProposalStatus.Superseded)]
    public void Approve_ForaDePendingApproval_DeveRetornarProposalSuperseded(ProposalStatus status)
    {
        var proposal = ProposalIn(status);
        var decision = proposal.Decision;

        var result = proposal.Approve(DecidedByUserId, DecidedAtUtc, "de novo");

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalSuperseded.Code);
        result.Error.Type.Should().Be(ErrorType.Conflict);
        proposal.Status.Should().Be(status);
        proposal.Decision.Should().BeSameAs(decision);
    }

    /// <summary>
    /// Valida que recusar fora de <see cref="ProposalStatus.PendingApproval"/> não troca o status.
    /// </summary>
    [Theory]
    [InlineData(ProposalStatus.Approved)]
    [InlineData(ProposalStatus.Rejected)]
    [InlineData(ProposalStatus.Superseded)]
    public void Reject_ForaDePendingApproval_DeveRetornarProposalSuperseded(ProposalStatus status)
    {
        var proposal = ProposalIn(status);
        var decision = proposal.Decision;

        var result = proposal.Reject(DecidedByUserId, DecidedAtUtc, "não");

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalSuperseded.Code);
        proposal.Status.Should().Be(status);
        proposal.Decision.Should().BeSameAs(decision);
    }

    /// <summary>
    /// Aposentar uma proposta aprovada marca Superseded, conserva a decisão e não cria sucessora.
    /// </summary>
    [Fact]
    public void MarkSuperseded_EmApproved_DeveAposentarSemCriarSucessora()
    {
        var proposal = ProposalIn(ProposalStatus.Approved);
        var decision = proposal.Decision;
        var version = proposal.Version;

        var result = proposal.MarkSuperseded();

        result.IsSuccess.Should().BeTrue();
        proposal.Status.Should().Be(ProposalStatus.Superseded);
        proposal.Version.Should().Be(version);
        proposal.Decision.Should().BeSameAs(decision);
        proposal.Decision!.Comment.Should().Be("ok");
    }

    /// <summary>
    /// Aposentar fora de Approved devolve Agents.ProposalSuperseded e não troca o status.
    /// </summary>
    [Theory]
    [InlineData(ProposalStatus.PendingApproval)]
    [InlineData(ProposalStatus.Rejected)]
    [InlineData(ProposalStatus.Superseded)]
    public void MarkSuperseded_ForaDeApproved_DeveRetornarProposalSuperseded(ProposalStatus status)
    {
        var proposal = ProposalIn(status);
        var decision = proposal.Decision;

        var result = proposal.MarkSuperseded();

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalSuperseded.Code);
        result.Error.Type.Should().Be(ErrorType.Conflict);
        proposal.Status.Should().Be(status);
        proposal.Decision.Should().BeSameAs(decision);
    }

    /// <summary>
    /// Sem proposta aprovada a seleção da vigente devolve Agents.ProposalNotFound.
    /// </summary>
    [Fact]
    public void SelectCurrentApproved_SemAprovada_DeveRetornarProposalNotFound()
    {
        var pending = ProposalIn(ProposalStatus.PendingApproval);
        var rejected = ProposalIn(ProposalStatus.Rejected);
        var superseded = ProposalIn(ProposalStatus.Superseded);

        var empty = AgentProposal.SelectCurrentApproved([]);
        var missing = AgentProposal.SelectCurrentApproved(null);
        var withoutApproved = AgentProposal.SelectCurrentApproved([pending, rejected, superseded, null!]);

        empty.IsFailure.Should().BeTrue();
        empty.Error.Code.Should().Be(AgentsErrors.ProposalNotFound.Code);
        empty.Error.Type.Should().Be(ErrorType.NotFound);
        missing.Error.Code.Should().Be(AgentsErrors.ProposalNotFound.Code);
        withoutApproved.Error.Code.Should().Be(AgentsErrors.ProposalNotFound.Code);
    }

    /// <summary>
    /// Com uma única aprovada a seleção devolve essa linha.
    /// </summary>
    [Fact]
    public void SelectCurrentApproved_ComUmaAprovada_DeveDevolverEssaLinha()
    {
        var pending = ProposalIn(ProposalStatus.PendingApproval);
        var approved = ProposalIn(ProposalStatus.Approved);

        var result = AgentProposal.SelectCurrentApproved([pending, approved]);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(approved);
    }

    /// <summary>
    /// Com duas aprovadas a seleção devolve a de maior versão.
    /// </summary>
    [Fact]
    public void SelectCurrentApproved_ComDuasAprovadas_DeveDevolverMaiorVersao()
    {
        var olderApproved = ProposalIn(ProposalStatus.Approved);
        var lineage = AgentProposal.Create(WorkspaceId, AgentKind.SocialIdeation, Guid.NewGuid(), PayloadJson).Value;
        var newerApproved = lineage.Supersede("{\"v\":2}").Value;
        newerApproved.Approve(DecidedByUserId, DecidedAtUtc, "maior").IsSuccess.Should().BeTrue();

        var result = AgentProposal.SelectCurrentApproved([olderApproved, newerApproved]);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(newerApproved);
        result.Value.Version.Should().Be(2);
        olderApproved.Version.Should().Be(1);
    }

    /// <summary>
    /// Empate de versão entre aprovadas desempata pelo identificador descendente.
    /// </summary>
    [Fact]
    public void SelectCurrentApproved_ComEmpateDeVersao_DeveDesempatarPorIdDescendente()
    {
        var first = ProposalIn(ProposalStatus.Approved);
        var second = ProposalIn(ProposalStatus.Approved);
        first.Version.Should().Be(second.Version);

        var expected = first.Id.CompareTo(second.Id) > 0 ? first : second;
        var result = AgentProposal.SelectCurrentApproved([first, second]);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(expected);
    }

    private static AgentProposal CreateProposal()
    {
        var result = AgentProposal.Create(WorkspaceId, AgentKind.SocialIdeation, RunId, PayloadJson);
        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }

    private static AgentProposal ProposalIn(ProposalStatus status)
    {
        var proposal = CreateProposal();
        switch (status)
        {
            case ProposalStatus.PendingApproval:
                return proposal;
            case ProposalStatus.Approved:
                proposal.Approve(DecidedByUserId, DecidedAtUtc, "ok").IsSuccess.Should().BeTrue();
                return proposal;
            case ProposalStatus.Rejected:
                proposal.Reject(DecidedByUserId, DecidedAtUtc, "não").IsSuccess.Should().BeTrue();
                return proposal;
            case ProposalStatus.Superseded:
                proposal.Supersede("{}").IsSuccess.Should().BeTrue();
                return proposal;
            default:
                throw new ArgumentOutOfRangeException(nameof(status), status, "Status de teste não mapeado.");
        }
    }
}
