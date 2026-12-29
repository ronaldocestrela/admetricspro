using Agents.Application.Runs.Commands.ScheduleMonthlySiteAudits;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Messaging.Scheduling;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Application.Tenants.Queries.GetTenantAgentUsageCeilings;
using BuildingBlocks.Infrastructure.MultiTenancy;
using Master.Application.Tenants.Queries.GetTenants;
using Microsoft.Extensions.Options;

namespace WebApi.Background;

/// <summary>
/// Worker que percorre tenants elegíveis e enfileira auditorias Seo e Geo no máximo uma vez por mês civil UTC.
/// O tick não crawleia: o consumidor existente executa a corrida.
/// </summary>
/// <param name="scopeFactory">Fábrica de escopos por tenant.</param>
/// <param name="options">Opções de agendamento.</param>
/// <param name="logger">Logger estruturado sem credenciais.</param>
public sealed class SiteAuditScheduleWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<SiteAuditScheduleOptions> options,
    ILogger<SiteAuditScheduleWorker> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (options.Value.Enabled)
            {
                try
                {
                    await RunCycleAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception)
                {
                    logger.LogError(
                        "Falha no ciclo de agenda mensal SEO/GEO. Verifique catálogo Master e bancos de tenant.");
                }
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(Math.Max(5, options.Value.IntervalSeconds)), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    /// <summary>
    /// Executa um ciclo completo respeitando lease e status de tenant.
    /// </summary>
    /// <param name="cancellationToken">Cancelamento do host.</param>
    /// <returns>Tarefa de processamento sequencial por tenant.</returns>
    public async Task RunCycleAsync(CancellationToken cancellationToken)
    {
        using var catalogScope = scopeFactory.CreateScope();
        var catalog = catalogScope.ServiceProvider;
        var messagingGate = catalog.GetRequiredService<IMessagingFeatureGate>();
        if (messagingGate.IsEnabled)
        {
            var lead = await catalog.GetRequiredService<IMessagingSchedulerLeader>().TryLeadCycleAsync(cancellationToken);
            if (lead.IsFailure)
            {
                logger.LogDebug("{Code}: ciclo de agenda SEO/GEO ignorado.", MessagingErrors.LeaseNotAcquired.Code);
                return;
            }
        }

        var sender = catalog.GetRequiredService<ICommandBus>();
        var tenants = await sender.SendAsync(new GetTenantsQuery(), cancellationToken);
        if (tenants.IsFailure)
        {
            logger.LogWarning("Catálogo de tenants indisponível para agenda SEO/GEO: {Code}", tenants.Error.Code);
            return;
        }

        foreach (var tenant in tenants.Value.Where(t => t.Status is "Active" or "Trial"))
        {
            try
            {
                await RunTenantAsync(tenant.Id, tenant.Subdomain, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    ex,
                    "Falha de agenda SEO/GEO no tenant {TenantId}; continuando com o próximo.",
                    tenant.Id);
            }
        }
    }

    /// <summary>
    /// Enfileira as auditorias mensais de um tenant com contexto isolado.
    /// </summary>
    /// <param name="tenantId">Identificador do tenant.</param>
    /// <param name="subdomain">Subdomínio do tenant para contexto.</param>
    /// <param name="cancellationToken">Cancelamento.</param>
    /// <returns>Tarefa de execução do comando de agenda.</returns>
    public async Task RunTenantAsync(Guid tenantId, string subdomain, CancellationToken cancellationToken)
    {
        using var tenantScope = scopeFactory.CreateScope();
        tenantScope.ServiceProvider.GetRequiredService<ITenantContextAccessor>().TenantContext =
            TenantContext.Create(tenantId, subdomain, TenantResolutionSource.None);
        var sender = tenantScope.ServiceProvider.GetRequiredService<ICommandBus>();
        var ceilings = await sender.SendAsync(new GetTenantAgentUsageCeilingsQuery(tenantId), cancellationToken);
        if (ceilings.IsFailure)
        {
            logger.LogWarning(
                "Tetos de agentes indisponíveis no tenant {TenantId}: {Code}",
                tenantId,
                ceilings.Error.Code);
            return;
        }

        await sender.SendAsync(
            new ScheduleMonthlySiteAuditsCommand(
                ceilings.Value.MonthlyLanguageTokens,
                ceilings.Value.MonthlyImages,
                ceilings.Value.MonthlyVideoSeconds,
                ceilings.Value.MonthlySiteCrawls),
            cancellationToken);
    }
}
