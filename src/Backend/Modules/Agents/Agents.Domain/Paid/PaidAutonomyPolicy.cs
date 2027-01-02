using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain.Paid;

/// <summary>
/// Política de autonomia de mídia paga de um workspace. O padrão de fábrica é <see cref="PaidAutonomyMode.RecommendOnly"/>.
/// </summary>
public sealed class PaidAutonomyPolicy : AggregateRoot<Guid>
{
    /// <summary>
    /// Piso padrão: 50% do orçamento diário aprovado.
    /// </summary>
    public const decimal DefaultBudgetFloorPercent = 50m;

    private PaidAutonomyPolicy(
        Guid id,
        Guid workspaceId,
        PaidAutonomyMode mode,
        decimal budgetFloorPercent)
        : base(id)
    {
        WorkspaceId = workspaceId;
        Mode = mode;
        BudgetFloorPercent = budgetFloorPercent;
    }

    private PaidAutonomyPolicy()
        : base(Guid.Empty)
    {
    }

    /// <summary>
    /// Obtém o workspace dono da política.
    /// </summary>
    public Guid WorkspaceId { get; private set; }

    /// <summary>
    /// Obtém o modo vigente.
    /// </summary>
    public PaidAutonomyMode Mode { get; private set; }

    /// <summary>
    /// Obtém o piso percentual do orçamento diário aprovado. Sempre maior que zero.
    /// </summary>
    public decimal BudgetFloorPercent { get; private set; }

    /// <summary>
    /// Cria a política padrão do workspace, sem persistir.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <returns>A política <see cref="PaidAutonomyMode.RecommendOnly"/> ou <see cref="AgentsErrors.WorkspaceRequired"/>.</returns>
    public static Result<PaidAutonomyPolicy> CreateDefault(Guid workspaceId) =>
        Create(workspaceId, PaidAutonomyMode.RecommendOnly, DefaultBudgetFloorPercent);

    /// <summary>
    /// Cria ou redefine a política. Piso zero ou negativo falha.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="mode">Modo de autonomia.</param>
    /// <param name="budgetFloorPercent">Piso percentual, maior que zero e até 100.</param>
    /// <returns>A política ou falha de contrato.</returns>
    public static Result<PaidAutonomyPolicy> Create(
        Guid workspaceId,
        PaidAutonomyMode mode,
        decimal budgetFloorPercent)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<PaidAutonomyPolicy>.Failure(AgentsErrors.WorkspaceRequired);
        }

        if (!Enum.IsDefined(mode) || budgetFloorPercent <= 0 || budgetFloorPercent > 100)
        {
            return Result<PaidAutonomyPolicy>.Failure(PaidErrors.PolicyInvalid);
        }

        return Result<PaidAutonomyPolicy>.Success(
            new PaidAutonomyPolicy(Guid.NewGuid(), workspaceId, mode, budgetFloorPercent));
    }

    /// <summary>
    /// Substitui modo e piso. Identificador e workspace permanecem.
    /// </summary>
    /// <param name="mode">Modo novo.</param>
    /// <param name="budgetFloorPercent">Piso novo.</param>
    /// <returns>Sucesso ou <see cref="PaidErrors.PolicyInvalid"/>.</returns>
    public Result Replace(PaidAutonomyMode mode, decimal budgetFloorPercent)
    {
        if (!Enum.IsDefined(mode) || budgetFloorPercent <= 0 || budgetFloorPercent > 100)
        {
            return Result.Failure(PaidErrors.PolicyInvalid);
        }

        Mode = mode;
        BudgetFloorPercent = budgetFloorPercent;
        return Result.Success();
    }

    /// <summary>
    /// Avalia se a ação é permitida no modo atual.
    /// </summary>
    /// <param name="action">Ação pedida.</param>
    /// <param name="approvedDailyBudget">Orçamento diário aprovado, usado no piso da redução.</param>
    /// <param name="proposedDailyBudget">Orçamento diário proposto, quando a ação mexe em verba.</param>
    /// <returns>Sucesso ou <see cref="PaidErrors.ActionNotAllowed"/> / <see cref="PaidErrors.PolicyDenied"/>.</returns>
    public Result Evaluate(
        PaidAutonomyAction action,
        decimal? approvedDailyBudget = null,
        decimal? proposedDailyBudget = null)
    {
        if (!Enum.IsDefined(action))
        {
            return Result.Failure(PaidErrors.PolicyDenied);
        }

        if (Mode == PaidAutonomyMode.RecommendOnly)
        {
            return Result.Failure(PaidErrors.ActionNotAllowed);
        }

        if (action is PaidAutonomyAction.IncreaseBudget
            or PaidAutonomyAction.IncreaseBid
            or PaidAutonomyAction.ExpandAudience
            or PaidAutonomyAction.CreateCampaign)
        {
            return Result.Failure(PaidErrors.PolicyDenied);
        }

        if (action == PaidAutonomyAction.Pause)
        {
            return Result.Success();
        }

        if (approvedDailyBudget is null or <= 0 || proposedDailyBudget is null)
        {
            return Result.Failure(PaidErrors.PolicyDenied);
        }

        var floor = approvedDailyBudget.Value * (BudgetFloorPercent / 100m);
        if (floor <= 0)
        {
            return Result.Failure(PaidErrors.PolicyInvalid);
        }

        if (proposedDailyBudget.Value < floor || proposedDailyBudget.Value >= approvedDailyBudget.Value)
        {
            return Result.Failure(PaidErrors.PolicyDenied);
        }

        return Result.Success();
    }
}
