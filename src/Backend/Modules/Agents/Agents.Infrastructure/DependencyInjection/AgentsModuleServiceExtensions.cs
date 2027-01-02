using System.Reflection;
using Agents.Application.Abstractions;
using Agents.Application.Paid;
using Agents.Application.Proposals;
using Agents.Application.Runs;
using Agents.Application.Strategy;
using Agents.Domain.Runs;
using Agents.Infrastructure.Persistence;
using Agents.Infrastructure.Persistence.Repositories;
using Agents.Infrastructure.Strategy;
using BuildingBlocks.Application.DependencyInjection;
using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Agents.Infrastructure.DependencyInjection;

/// <summary>
/// Registro de composição do bounded context Agents na raiz WebApi.
/// </summary>
public static class AgentsModuleServiceExtensions
{
    /// <summary>
    /// Registra validadores, persistência do schema agents, o ledger de cota, o gate de proposta, o cliente HTTP do estrategista e o migrador do módulo.
    /// </summary>
    /// <param name="services">Coleção de serviços da aplicação.</param>
    /// <param name="configuration">Configuração da aplicação, reservada para opções futuras do módulo.</param>
    /// <returns>A coleção de serviços para encadeamento fluente.</returns>
    public static IServiceCollection AddAgentsModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        AgentRunInProgressErrorJsonRegistration.Register();
        services.AddMessaging(Assembly.Load(new AssemblyName("Agents.Application")));

        services.AddScoped<AgentsDbContextFactory>();
        services.AddScoped<ITenantDbContextFactory<AgentsDbContext>>(sp =>
            sp.GetRequiredService<AgentsDbContextFactory>());
        services.AddScoped<AgentsDbContextAccessor>();
        services.AddScoped<IAgentRunRepository, AgentRunRepository>();
        services.AddScoped<IAgentProposalRepository, AgentProposalRepository>();
        services.AddScoped<IClientDossierRepository, ClientDossierRepository>();
        services.AddScoped<IAgentHandoffRepository, AgentHandoffRepository>();
        services.AddScoped<IAgentUsageLedgerRepository, AgentUsageLedgerRepository>();
        services.AddScoped<IPaidAutonomyPolicyRepository, PaidAutonomyPolicyRepository>();
        services.AddScoped<IAgentsUnitOfWork, AgentsUnitOfWork>();
        services.TryAddScoped<IPaidCreativeResolver, UnresolvedPaidCreativeResolver>();
        services.TryAddScoped<IPaidPlanWorkspaceContext, DisconnectedPaidPlanWorkspaceContext>();
        services.AddScoped<IAgentRunEnqueueCommitter, AgentRunEnqueueCommitter>();
        services.AddScoped<IAgentRunEnqueueService, AgentRunEnqueueService>();
        services.AddScoped<IAgentRunExecutor, FakeAgentRunExecutor>();
        services.TryAddScoped<IAgentsFeaturePolicy, DisabledAgentsFeaturePolicy>();
        services.TryAddScoped<IAgentsPaidMutationGuard, AgentsPaidMutationGuard>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IProposalGateRegistry>(_ => ProposalGateRegistry.CreateDefault());
        services.AddScoped<IAgentsSchemaMigrator, AgentsSchemaMigrator>();
        services.Configure<StrategistAiOptions>(options =>
        {
            var section = configuration.GetSection(StrategistAiOptions.SectionName);
            options.BaseUrl = configuration["SITE_AI_BASE_URL"] ?? section["BaseUrl"] ?? string.Empty;
            options.ApiKey = configuration["SITE_AI_API_KEY"] ?? section["ApiKey"] ?? string.Empty;
            options.Model = section["StrategistModel"] ?? section["Model"] ?? string.Empty;
            if (double.TryParse(section["Temperature"], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var temperature))
            {
                options.Temperature = temperature;
            }

            options.MaxTokens = 4000;
            if (int.TryParse(section["StrategistMaxTokens"], out var strategistMax) && strategistMax >= 4000)
            {
                options.MaxTokens = strategistMax;
            }

            options.TimeoutSeconds = 60;
            if (int.TryParse(section["StrategistTimeoutSeconds"], out var timeout) && timeout > 0)
            {
                options.TimeoutSeconds = timeout;
            }
        });
        services.AddHttpClient<IDigitalStrategistAgent, HttpDigitalStrategistAgent>((sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<StrategistAiOptions>>().Value;
                if (!string.IsNullOrWhiteSpace(options.BaseUrl))
                {
                    client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
                }

                var timeoutSeconds = options.TimeoutSeconds > 0 ? options.TimeoutSeconds : 60;
                client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
            })
            .RemoveAllLoggers();

        return services;
    }
}
