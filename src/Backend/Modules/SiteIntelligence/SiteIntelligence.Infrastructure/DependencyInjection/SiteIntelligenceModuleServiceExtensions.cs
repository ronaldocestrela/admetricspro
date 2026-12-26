using System.Reflection;
using BuildingBlocks.Application.DependencyInjection;
using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Application.Reports;
using SiteIntelligence.Infrastructure.Persistence;
using SiteIntelligence.Infrastructure.Persistence.Repositories;

namespace SiteIntelligence.Infrastructure.DependencyInjection;

/// <summary>
/// Registro de composição do bounded context SiteIntelligence na raiz WebApi.
/// </summary>
public static class SiteIntelligenceModuleServiceExtensions
{
    /// <summary>
    /// Registra o pipeline in-process, a persistência do schema siteintel e o migrador do módulo.
    /// </summary>
    /// <param name="services">Coleção de serviços da aplicação.</param>
    /// <param name="configuration">Configuração da aplicação, reservada para opções futuras do módulo.</param>
    /// <returns>A coleção de serviços para encadeamento fluente.</returns>
    public static IServiceCollection AddSiteIntelligenceModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddMessaging(Assembly.Load(new AssemblyName("SiteIntelligence.Application")));

        services.AddScoped<SiteIntelligenceDbContextFactory>();
        services.AddScoped<ITenantDbContextFactory<SiteIntelligenceDbContext>>(sp =>
            sp.GetRequiredService<SiteIntelligenceDbContextFactory>());
        services.AddScoped<SiteIntelligenceDbContextAccessor>();
        services.AddScoped<ISiteReportRepository, SiteReportRepository>();
        services.AddScoped<ISiteReportStore, SiteReportStore>();
        services.AddScoped<ISiteIntelligenceUnitOfWork, SiteIntelligenceUnitOfWork>();
        services.AddScoped<ISiteIntelligenceSchemaMigrator, SiteIntelligenceSchemaMigrator>();

        return services;
    }
}
