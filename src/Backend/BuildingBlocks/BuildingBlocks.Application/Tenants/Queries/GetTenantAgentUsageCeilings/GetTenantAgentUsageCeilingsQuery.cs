using BuildingBlocks.Application.Messaging;

namespace BuildingBlocks.Application.Tenants.Queries.GetTenantAgentUsageCeilings;

/// <summary>
/// Consulta inter-módulos dos tetos mensais de uso dos agentes do plano do inquilino.
/// </summary>
/// <param name="TenantId">Identificador do inquilino no catálogo Master.</param>
public sealed record GetTenantAgentUsageCeilingsQuery(Guid TenantId) : IQuery<TenantAgentUsageCeilingsDto>;
