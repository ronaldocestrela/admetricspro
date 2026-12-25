using Agents.Application.Dossiers.DTOs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;

namespace Agents.Application.Dossiers.Queries.GetClientDossier;

/// <summary>
/// Lê a revisão vigente do dossiê de um workspace.
/// </summary>
/// <param name="WorkspaceId">Identificador do workspace cliente.</param>
[RequireTenantPermission(TenantPermission.AgentsRead, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record GetClientDossierQuery(Guid WorkspaceId) : IQuery<ClientDossierDto>;
