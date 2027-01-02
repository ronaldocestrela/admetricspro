using Agents.Application.Abstractions;
using Agents.Application.Dossiers.DTOs;
using Agents.Domain;
using Agents.Domain.Dossiers;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Dossiers.Commands.UpsertClientDossier;

/// <summary>
/// Persiste a primeira revisão do dossiê ou abre a versão seguinte e marca a anterior como substituída.
/// </summary>
public sealed class UpsertClientDossierCommandHandler : ICommandHandler<UpsertClientDossierCommand, ClientDossierDto>
{
    private readonly IClientDossierRepository _repository;
    private readonly IAgentsUnitOfWork _unitOfWork;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="UpsertClientDossierCommandHandler"/>.
    /// </summary>
    /// <param name="repository">Repositório do dossiê no banco do tenant.</param>
    /// <param name="unitOfWork">Unidade de trabalho do bounded context Agents.</param>
    public UpsertClientDossierCommandHandler(
        IClientDossierRepository repository,
        IAgentsUnitOfWork unitOfWork)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    /// <inheritdoc />
    public async Task<Result<ClientDossierDto>> Handle(
        UpsertClientDossierCommand request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<ClientDossierDto>.Failure(AgentsErrors.WorkspaceRequired);
        }

        var current = await _repository.GetCurrentByWorkspaceAsync(request.WorkspaceId, cancellationToken);
        if (current is null)
        {
            var created = ClientDossier.Create(
                request.WorkspaceId,
                request.SiteUrl ?? string.Empty,
                request.Offer ?? string.Empty,
                request.Icp ?? string.Empty,
                request.MonthlyMediaBudget,
                request.Channels,
                request.Country,
                request.City,
                request.ForbiddenTerms,
                request.Competitors,
                request.DisallowedClaims,
                request.DestinationHostAllowlist);
            if (created.IsFailure)
            {
                return Result<ClientDossierDto>.Failure(created.Error);
            }

            await _repository.AddAsync(created.Value, cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);
            return Result<ClientDossierDto>.Success(ClientDossierDto.From(created.Value));
        }

        var replaced = current.Replace(
            request.SiteUrl ?? string.Empty,
            request.Offer ?? string.Empty,
            request.Icp ?? string.Empty,
            request.MonthlyMediaBudget,
            request.Channels,
            request.Country,
            request.City,
            request.ForbiddenTerms,
            request.Competitors,
            request.DisallowedClaims,
            request.DestinationHostAllowlist);
        if (replaced.IsFailure)
        {
            return Result<ClientDossierDto>.Failure(replaced.Error);
        }

        await _repository.UpdateAsync(current, cancellationToken);
        await _repository.AddAsync(replaced.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result<ClientDossierDto>.Success(ClientDossierDto.From(replaced.Value));
    }
}
