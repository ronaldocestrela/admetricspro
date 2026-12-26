using Agents.Application.Abstractions;
using Analytics.Application.Abstractions;
using BuildingBlocks.Domain.Primitives;
using Master.Application.Services;
using Master.Domain.Tenants;
using Master.Infrastructure.Services;
using SiteIntelligence.Application.Abstractions;
using SocialPublishing.Application.Abstractions;

namespace WebApi.Infrastructure;

/// <summary>
/// Decorator de provisionamento que aplica migrações dos schemas social, analytics, agents e siteintel após o pipeline operacional do Master.
/// </summary>
public sealed class SocialPublishingTenantProvisioningDecorator : ITenantProvisioningService
{
    private readonly TenantProvisioningService _inner;
    private readonly ISocialPublishingSchemaMigrator _schemaMigrator;
    private readonly IAnalyticsSchemaMigrator _analyticsSchemaMigrator;
    private readonly IAgentsSchemaMigrator _agentsSchemaMigrator;
    private readonly ISiteIntelligenceSchemaMigrator _siteIntelligenceSchemaMigrator;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="SocialPublishingTenantProvisioningDecorator"/>.
    /// </summary>
    /// <param name="inner">Serviço de provisionamento operacional do módulo Master.</param>
    /// <param name="schemaMigrator">Migrador do schema social.</param>
    /// <param name="analyticsSchemaMigrator">Migrador do schema analytics.</param>
    /// <param name="agentsSchemaMigrator">Migrador do schema agents.</param>
    /// <param name="siteIntelligenceSchemaMigrator">Migrador do schema siteintel.</param>
    public SocialPublishingTenantProvisioningDecorator(
        TenantProvisioningService inner,
        ISocialPublishingSchemaMigrator schemaMigrator,
        IAnalyticsSchemaMigrator analyticsSchemaMigrator,
        IAgentsSchemaMigrator agentsSchemaMigrator,
        ISiteIntelligenceSchemaMigrator siteIntelligenceSchemaMigrator)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _schemaMigrator = schemaMigrator ?? throw new ArgumentNullException(nameof(schemaMigrator));
        _analyticsSchemaMigrator = analyticsSchemaMigrator ?? throw new ArgumentNullException(nameof(analyticsSchemaMigrator));
        _agentsSchemaMigrator = agentsSchemaMigrator ?? throw new ArgumentNullException(nameof(agentsSchemaMigrator));
        _siteIntelligenceSchemaMigrator = siteIntelligenceSchemaMigrator
            ?? throw new ArgumentNullException(nameof(siteIntelligenceSchemaMigrator));
    }

    /// <inheritdoc />
    public async Task<Result<TenantId>> ProvisionTenantDatabaseAsync(
        ProvisionTenantCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _inner.ProvisionTenantDatabaseAsync(command, cancellationToken);
        if (result.IsFailure)
        {
            return result;
        }

        var migrationResult = await _schemaMigrator.ApplyForTenantAsync(result.Value.Value, cancellationToken);
        if (migrationResult.IsFailure)
        {
            return Result<TenantId>.Failure(migrationResult.Error);
        }

        var analyticsMigrationResult = await _analyticsSchemaMigrator.ApplyForTenantAsync(result.Value.Value, cancellationToken);
        if (analyticsMigrationResult.IsFailure)
        {
            return Result<TenantId>.Failure(analyticsMigrationResult.Error);
        }

        var agentsMigrationResult = await _agentsSchemaMigrator.ApplyForTenantAsync(result.Value.Value, cancellationToken);
        if (agentsMigrationResult.IsFailure)
        {
            return Result<TenantId>.Failure(agentsMigrationResult.Error);
        }

        var siteIntelligenceMigrationResult = await _siteIntelligenceSchemaMigrator.ApplyForTenantAsync(
            result.Value.Value,
            cancellationToken);
        if (siteIntelligenceMigrationResult.IsFailure)
        {
            return Result<TenantId>.Failure(siteIntelligenceMigrationResult.Error);
        }

        return result;
    }

    /// <inheritdoc />
    public Task<Result<TenantId>> ProvisionTenantDatabaseAsync(
        string companyName,
        string cnpj,
        string subdomain,
        CancellationToken cancellationToken)
    {
        return ProvisionTenantDatabaseAsync(
            new ProvisionTenantCommand(companyName, cnpj, subdomain),
            cancellationToken);
    }
}
