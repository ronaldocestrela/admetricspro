using Agents.Application.Abstractions;
using Analytics.Application.Abstractions;
using Master.Application.Abstractions;
using Master.Application.Tenants.Queries.GetTenants;
using SiteIntelligence.Application.Abstractions;
using SocialPublishing.Application.Abstractions;
using BuildingBlocks.Application.Messaging;

namespace WebApi.Background;

/// <summary>
/// Aplica migrações pendentes dos schemas social, analytics, agents e siteintel em todos os tenants ativos no startup do host.
/// </summary>
public sealed class SocialPublishingTenantMigrationHostedService : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IHostEnvironment _environment;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SocialPublishingTenantMigrationHostedService> _logger;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="SocialPublishingTenantMigrationHostedService"/>.
    /// </summary>
    /// <param name="serviceProvider">Provedor de serviços raiz.</param>
    /// <param name="environment">Ambiente de hospedagem.</param>
    /// <param name="configuration">Configuração da aplicação.</param>
    /// <param name="logger">Logger estruturado.</param>
    public SocialPublishingTenantMigrationHostedService(
        IServiceProvider serviceProvider,
        IHostEnvironment environment,
        IConfiguration configuration,
        ILogger<SocialPublishingTenantMigrationHostedService> logger)
    {
        _serviceProvider = serviceProvider;
        _environment = environment;
        _configuration = configuration;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (_environment.IsEnvironment("Testing"))
        {
            return;
        }

        if (!_configuration.GetValue<bool>("DatabaseMigrations:ApplyMasterMigrationsOnStartup", false))
        {
            return;
        }

        _logger.LogInformation("Iniciando migrações operacionais, sociais, analytics, agents e siteintel para tenants ativos...");

        using var scope = _serviceProvider.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ICommandBus>();
        var operationalMigrator = scope.ServiceProvider.GetRequiredService<ITenantOperationalSchemaMigrator>();
        var migrator = scope.ServiceProvider.GetRequiredService<ISocialPublishingSchemaMigrator>();
        var analyticsMigrator = scope.ServiceProvider.GetRequiredService<IAnalyticsSchemaMigrator>();
        var agentsMigrator = scope.ServiceProvider.GetRequiredService<IAgentsSchemaMigrator>();
        var siteIntelligenceMigrator = scope.ServiceProvider.GetRequiredService<ISiteIntelligenceSchemaMigrator>();

        var tenantsResult = await sender.SendAsync(new GetTenantsQuery(), cancellationToken);
        if (tenantsResult.IsFailure)
        {
            _logger.LogError(
                "Falha ao listar tenants para migração social: {Code} - {Message}",
                tenantsResult.Error.Code,
                tenantsResult.Error.Description);
            throw new InvalidOperationException($"Falha ao listar tenants: {tenantsResult.Error.Description}");
        }

        foreach (var tenant in tenantsResult.Value.Where(t => t.Status is "Active" or "Trial"))
        {
            var operationalMigrationResult = await operationalMigrator.ApplyForTenantAsync(tenant.Id, cancellationToken);
            if (operationalMigrationResult.IsFailure)
            {
                _logger.LogError(
                    "Migração operacional falhou para tenant {TenantId}: {Code} - {Message}",
                    tenant.Id,
                    operationalMigrationResult.Error.Code,
                    operationalMigrationResult.Error.Description);
                throw new InvalidOperationException(
                    $"Migração operacional falhou para tenant {tenant.Id}: {operationalMigrationResult.Error.Description}");
            }

            var migrationResult = await migrator.ApplyForTenantAsync(tenant.Id, cancellationToken);
            if (migrationResult.IsFailure)
            {
                _logger.LogError(
                    "Migração social falhou para tenant {TenantId}: {Code} - {Message}",
                    tenant.Id,
                    migrationResult.Error.Code,
                    migrationResult.Error.Description);
                throw new InvalidOperationException(
                    $"Migração social falhou para tenant {tenant.Id}: {migrationResult.Error.Description}");
            }

            var analyticsMigrationResult = await analyticsMigrator.ApplyForTenantAsync(tenant.Id, cancellationToken);
            if (analyticsMigrationResult.IsFailure)
            {
                _logger.LogError(
                    "Migração analytics falhou para tenant {TenantId}: {Code} - {Message}",
                    tenant.Id,
                    analyticsMigrationResult.Error.Code,
                    analyticsMigrationResult.Error.Description);
                throw new InvalidOperationException(
                    $"Migração analytics falhou para tenant {tenant.Id}: {analyticsMigrationResult.Error.Description}");
            }

            var agentsMigrationResult = await agentsMigrator.ApplyForTenantAsync(tenant.Id, cancellationToken);
            if (agentsMigrationResult.IsFailure)
            {
                _logger.LogError(
                    "Migração agents falhou para tenant {TenantId}: {Code} - {Message}",
                    tenant.Id,
                    agentsMigrationResult.Error.Code,
                    agentsMigrationResult.Error.Description);
                throw new InvalidOperationException(
                    $"Migração agents falhou para tenant {tenant.Id}: {agentsMigrationResult.Error.Description}");
            }

            var siteIntelligenceMigrationResult = await siteIntelligenceMigrator.ApplyForTenantAsync(
                tenant.Id,
                cancellationToken);
            if (siteIntelligenceMigrationResult.IsFailure)
            {
                _logger.LogError(
                    "Migração siteintel falhou para tenant {TenantId}: {Code} - {Message}",
                    tenant.Id,
                    siteIntelligenceMigrationResult.Error.Code,
                    siteIntelligenceMigrationResult.Error.Description);
                throw new InvalidOperationException(
                    $"Migração siteintel falhou para tenant {tenant.Id}: {siteIntelligenceMigrationResult.Error.Description}");
            }
        }

        _logger.LogInformation("Migrações dos schemas social, analytics, agents e siteintel concluídas para tenants elegíveis.");
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
