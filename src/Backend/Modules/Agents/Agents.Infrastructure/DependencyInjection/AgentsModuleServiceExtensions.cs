using System.Reflection;
using Agents.Application.Abstractions;
using Agents.Application.Proposals;
using Agents.Application.Runs;
using Agents.Domain.Runs;
using Agents.Infrastructure.Persistence;
using Agents.Infrastructure.Persistence.Repositories;
using BuildingBlocks.Application.DependencyInjection;
using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agents.Infrastructure.DependencyInjection;

/// <summary>
/// Registro de composição do bounded context Agents na raiz WebApi.
/// </summary>
public static class AgentsModuleServiceExtensions
{
    /// <summary>
    /// Registra MediatR, validadores, persistência do schema agents, o ledger de cota, o gate de proposta e o migrador do módulo.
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
        services.AddScoped<IAgentsUnitOfWork, AgentsUnitOfWork>();
        services.AddScoped<IAgentRunEnqueueCommitter, AgentRunEnqueueCommitter>();
        services.AddScoped<IAgentRunExecutor, FakeAgentRunExecutor>();
        services.TryAddScoped<IAgentsFeaturePolicy, DisabledAgentsFeaturePolicy>();
        services.TryAddScoped<IAgentsPaidMutationGuard, AgentsPaidMutationGuard>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IProposalGateRegistry>(_ => ProposalGateRegistry.CreateDefault());
        services.AddScoped<IAgentsSchemaMigrator, AgentsSchemaMigrator>();

        return services;
    }
}
