using Agents.Application.Abstractions;
using Agents.Application.Paid.DTOs;
using Agents.Domain;
using Agents.Domain.Paid;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Paid.Commands.UpsertPaidAutonomyPolicy;

/// <summary>
/// Persiste a política de autonomia paga e commita uma vez.
/// </summary>
public sealed class UpsertPaidAutonomyPolicyCommandHandler
    : ICommandHandler<UpsertPaidAutonomyPolicyCommand, PaidAutonomyPolicyDto>
{
    private readonly IPaidAutonomyPolicyRepository _policies;
    private readonly IAgentsUnitOfWork _unitOfWork;

    /// <summary>
    /// Inicializa o manipulador.
    /// </summary>
    /// <param name="policies">Repositório da política.</param>
    /// <param name="unitOfWork">Commit do schema agents.</param>
    public UpsertPaidAutonomyPolicyCommandHandler(
        IPaidAutonomyPolicyRepository policies,
        IAgentsUnitOfWork unitOfWork)
    {
        _policies = policies ?? throw new ArgumentNullException(nameof(policies));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    /// <inheritdoc />
    public async Task<Result<PaidAutonomyPolicyDto>> Handle(
        UpsertPaidAutonomyPolicyCommand request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<PaidAutonomyPolicyDto>.Failure(AgentsErrors.WorkspaceRequired);
        }

        var floor = request.BudgetFloorPercent ?? PaidAutonomyPolicy.DefaultBudgetFloorPercent;
        var current = await _policies.GetByWorkspaceAsync(request.WorkspaceId, cancellationToken);
        if (current is null)
        {
            var created = PaidAutonomyPolicy.Create(request.WorkspaceId, request.Mode, floor);
            if (created.IsFailure)
            {
                return Result<PaidAutonomyPolicyDto>.Failure(created.Error);
            }

            await _policies.AddAsync(created.Value, cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);
            return Result<PaidAutonomyPolicyDto>.Success(PaidAutonomyPolicyDto.From(created.Value));
        }

        var replaced = current.Replace(request.Mode, floor);
        if (replaced.IsFailure)
        {
            return Result<PaidAutonomyPolicyDto>.Failure(replaced.Error);
        }

        await _policies.UpdateAsync(current, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result<PaidAutonomyPolicyDto>.Success(PaidAutonomyPolicyDto.From(current));
    }
}
