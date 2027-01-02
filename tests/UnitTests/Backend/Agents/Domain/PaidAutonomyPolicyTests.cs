using Agents.Domain;
using Agents.Domain.Paid;
using FluentAssertions;

namespace UnitTests.Backend.Agents.Domain;

/// <summary>
/// Testes da política de autonomia de mídia paga (roadmap 03, fase 1.3).
/// </summary>
public sealed class PaidAutonomyPolicyTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");

    /// <summary>
    /// Sem política gravada o padrão é RecommendOnly com piso de 50%.
    /// </summary>
    [Fact]
    public void CreateDefault_DeveNascerRecommendOnlyComPisoCinquenta()
    {
        var created = PaidAutonomyPolicy.CreateDefault(WorkspaceId);

        created.IsSuccess.Should().BeTrue();
        created.Value.Mode.Should().Be(PaidAutonomyMode.RecommendOnly);
        created.Value.BudgetFloorPercent.Should().Be(PaidAutonomyPolicy.DefaultBudgetFloorPercent);
    }

    /// <summary>
    /// No modo RecommendOnly qualquer escrita devolve Paid.ActionNotAllowed.
    /// </summary>
    [Theory]
    [InlineData(PaidAutonomyAction.Pause)]
    [InlineData(PaidAutonomyAction.DecreaseBudget)]
    [InlineData(PaidAutonomyAction.IncreaseBudget)]
    [InlineData(PaidAutonomyAction.CreateCampaign)]
    public void Evaluate_RecommendOnly_DeveRecusarEscrita(PaidAutonomyAction action)
    {
        var policy = PaidAutonomyPolicy.CreateDefault(WorkspaceId).Value;

        var result = policy.Evaluate(action, approvedDailyBudget: 100m, proposedDailyBudget: 80m);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(PaidErrors.ActionNotAllowed.Code);
    }

    /// <summary>
    /// PauseAndBudgetDown aceita pausar e reduzir até o piso.
    /// </summary>
    [Fact]
    public void Evaluate_PauseAndBudgetDown_DeveAceitarPausaEReducaoAteOPiso()
    {
        var policy = PaidAutonomyPolicy.Create(WorkspaceId, PaidAutonomyMode.PauseAndBudgetDown, 50m).Value;

        policy.Evaluate(PaidAutonomyAction.Pause).IsSuccess.Should().BeTrue();
        policy.Evaluate(PaidAutonomyAction.DecreaseBudget, 100m, 50m).IsSuccess.Should().BeTrue();
        policy.Evaluate(PaidAutonomyAction.DecreaseBudget, 100m, 80m).IsSuccess.Should().BeTrue();
    }

    /// <summary>
    /// Aumentar orçamento, lance, público ou criar campanha devolve Paid.PolicyDenied.
    /// </summary>
    [Theory]
    [InlineData(PaidAutonomyAction.IncreaseBudget)]
    [InlineData(PaidAutonomyAction.IncreaseBid)]
    [InlineData(PaidAutonomyAction.ExpandAudience)]
    [InlineData(PaidAutonomyAction.CreateCampaign)]
    public void Evaluate_PauseAndBudgetDown_DeveRecusarAumentoECriacao(PaidAutonomyAction action)
    {
        var policy = PaidAutonomyPolicy.Create(WorkspaceId, PaidAutonomyMode.PauseAndBudgetDown, 50m).Value;

        var result = policy.Evaluate(action, 100m, 120m);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(PaidErrors.PolicyDenied.Code);
    }

    /// <summary>
    /// Redução abaixo do piso devolve Paid.PolicyDenied.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoReducaoAbaixoDoPiso_DeveRetornarPolicyDenied()
    {
        var policy = PaidAutonomyPolicy.Create(WorkspaceId, PaidAutonomyMode.PauseAndBudgetDown, 50m).Value;

        var result = policy.Evaluate(PaidAutonomyAction.DecreaseBudget, 100m, 49m);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(PaidErrors.PolicyDenied.Code);
    }

    /// <summary>
    /// Piso zero ou negativo falha o contrato. O piso nunca é zero.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_QuandoPisoNaoPositivo_DeveRetornarPolicyInvalid(decimal floor)
    {
        var created = PaidAutonomyPolicy.Create(WorkspaceId, PaidAutonomyMode.PauseAndBudgetDown, floor);

        created.IsFailure.Should().BeTrue();
        created.Error.Code.Should().Be(PaidErrors.PolicyInvalid.Code);
    }
}
