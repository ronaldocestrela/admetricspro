using Agents.Application.Abstractions;
using Agents.Application.Paid.DTOs;
using Agents.Domain;
using Agents.Domain.Paid;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Paid.Queries.GetPaidAutonomyPolicy;

/// <summary>
/// Manipulador de <see cref="GetPaidAutonomyPolicyQuery"/>.
/// </summary>
public sealed class GetPaidAutonomyPolicyQueryHandler
    : IQueryHandler<GetPaidAutonomyPolicyQuery, PaidAutonomyPolicyDto>
{
    private readonly IPaidAutonomyPolicyRepository _policies;

    /// <summary>
    /// Inicializa o manipulador.
    /// </summary>
    /// <param name="policies">Repositório da política no schema agents.</param>
    public GetPaidAutonomyPolicyQueryHandler(IPaidAutonomyPolicyRepository policies)
    {
        _policies = policies ?? throw new ArgumentNullException(nameof(policies));
    }

    /// <inheritdoc />
    public async Task<Result<PaidAutonomyPolicyDto>> Handle(
        GetPaidAutonomyPolicyQuery request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<PaidAutonomyPolicyDto>.Failure(AgentsErrors.WorkspaceRequired);
        }

        var current = await _policies.GetByWorkspaceAsync(request.WorkspaceId, cancellationToken);
        if (current is not null)
        {
            return Result<PaidAutonomyPolicyDto>.Success(PaidAutonomyPolicyDto.From(current));
        }

        var fallback = PaidAutonomyPolicy.CreateDefault(request.WorkspaceId);
        return fallback.IsFailure
            ? Result<PaidAutonomyPolicyDto>.Failure(fallback.Error)
            : Result<PaidAutonomyPolicyDto>.Success(PaidAutonomyPolicyDto.From(fallback.Value));
    }
}
