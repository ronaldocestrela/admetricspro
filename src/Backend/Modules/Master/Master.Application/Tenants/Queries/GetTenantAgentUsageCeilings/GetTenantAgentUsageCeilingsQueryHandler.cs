using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Tenants.Queries.GetTenantAgentUsageCeilings;
using BuildingBlocks.Domain.Primitives;
using Master.Application.Repositories;
using Master.Domain.Plans;
using Master.Domain.Tenants;

namespace Master.Application.Tenants.Queries.GetTenantAgentUsageCeilings;

/// <summary>
/// Lê os tetos mensais de agentes do plano do inquilino, com fallback por tier.
/// </summary>
public sealed class GetTenantAgentUsageCeilingsQueryHandler
    : IQueryHandler<GetTenantAgentUsageCeilingsQuery, TenantAgentUsageCeilingsDto>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IPlanRepository _planRepository;

    /// <summary>
    /// Inicializa o handler com os repositórios do catálogo Master.
    /// </summary>
    /// <param name="tenantRepository">Repositório de inquilinos.</param>
    /// <param name="planRepository">Repositório de planos.</param>
    public GetTenantAgentUsageCeilingsQueryHandler(
        ITenantRepository tenantRepository,
        IPlanRepository planRepository)
    {
        _tenantRepository = tenantRepository ?? throw new ArgumentNullException(nameof(tenantRepository));
        _planRepository = planRepository ?? throw new ArgumentNullException(nameof(planRepository));
    }

    /// <inheritdoc />
    public async Task<Result<TenantAgentUsageCeilingsDto>> Handle(
        GetTenantAgentUsageCeilingsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.TenantId == Guid.Empty)
        {
            return Result<TenantAgentUsageCeilingsDto>.Failure(
                Error.Validation("Tenant.InvalidId", "O identificador do inquilino não pode ser vazio."));
        }

        var tenant = await _tenantRepository.GetByIdAsync(new TenantId(request.TenantId), cancellationToken);
        if (tenant is null)
        {
            return Result<TenantAgentUsageCeilingsDto>.Failure(
                Error.NotFound("Tenant.NotFound", $"Inquilino com identificador '{request.TenantId}' não encontrado no catálogo."));
        }

        var plan = await _planRepository.GetByTierAsync(tenant.Tier, cancellationToken);
        var limits = plan?.AgentUsageLimits ?? PlanAgentUsageLimits.DefaultForTier(tenant.Tier);
        return Result<TenantAgentUsageCeilingsDto>.Success(new TenantAgentUsageCeilingsDto(
            tenant.Tier.ToString(),
            limits.MonthlyLanguageTokens,
            limits.MonthlyImages,
            limits.MonthlyVideoSeconds,
            limits.MonthlySiteCrawls));
    }
}
