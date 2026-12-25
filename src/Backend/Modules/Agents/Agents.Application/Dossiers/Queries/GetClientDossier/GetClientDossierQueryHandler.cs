using Agents.Application.Abstractions;
using Agents.Application.Dossiers.DTOs;
using Agents.Domain;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Dossiers.Queries.GetClientDossier;

/// <summary>
/// Manipulador da consulta <see cref="GetClientDossierQuery"/>.
/// </summary>
public sealed class GetClientDossierQueryHandler : IQueryHandler<GetClientDossierQuery, ClientDossierDto>
{
    private readonly IClientDossierRepository _repository;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="GetClientDossierQueryHandler"/>.
    /// </summary>
    /// <param name="repository">Repositório do dossiê no banco do tenant.</param>
    public GetClientDossierQueryHandler(IClientDossierRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    /// <inheritdoc />
    public async Task<Result<ClientDossierDto>> Handle(
        GetClientDossierQuery request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<ClientDossierDto>.Failure(AgentsErrors.WorkspaceRequired);
        }

        var current = await _repository.GetCurrentByWorkspaceAsync(request.WorkspaceId, cancellationToken);
        if (current is null)
        {
            return Result<ClientDossierDto>.Failure(AgentsErrors.DossierNotFound);
        }

        return Result<ClientDossierDto>.Success(ClientDossierDto.From(current));
    }
}
