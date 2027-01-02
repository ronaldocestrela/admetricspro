using Agents.Application.Dossiers.DTOs;
using Agents.Domain.Dossiers;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;

namespace Agents.Application.Dossiers.Commands.UpsertClientDossier;

/// <summary>
/// Cria a primeira revisão do dossiê ou substitui a vigente por uma nova versão.
/// </summary>
/// <param name="WorkspaceId">Identificador do workspace cliente.</param>
/// <param name="SiteUrl">URL absoluta https do site.</param>
/// <param name="Offer">Oferta do cliente.</param>
/// <param name="Icp">ICP do cliente.</param>
/// <param name="MonthlyMediaBudget">Orçamento mensal de mídia. Zero é válido.</param>
/// <param name="Channels">Canais autorizados. Lista vazia é válida; nulo não.</param>
/// <param name="Country">País da praça.</param>
/// <param name="City">Cidade da praça, ou nulo.</param>
/// <param name="ForbiddenTerms">Termos proibidos extras. Nulo vira lista vazia.</param>
/// <param name="Competitors">Concorrentes. Nulo vira lista vazia.</param>
/// <param name="DisallowedClaims">Promessas que não podem ser feitas. Nulo vira lista vazia.</param>
/// <param name="DestinationHostAllowlist">Hosts extras de URL de destino. Nulo vira lista vazia.</param>
[RequireTenantPermission(TenantPermission.AgentsDossierWrite, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record UpsertClientDossierCommand(
    Guid WorkspaceId,
    string? SiteUrl,
    string? Offer,
    string? Icp,
    decimal MonthlyMediaBudget,
    IReadOnlyList<AcquisitionChannel>? Channels,
    string? Country,
    string? City,
    IReadOnlyList<string>? ForbiddenTerms,
    IReadOnlyList<string>? Competitors,
    IReadOnlyList<string>? DisallowedClaims,
    IReadOnlyList<string>? DestinationHostAllowlist = null) : ICommand<ClientDossierDto>;
