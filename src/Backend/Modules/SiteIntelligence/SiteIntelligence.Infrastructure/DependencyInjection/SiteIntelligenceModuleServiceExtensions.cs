using System.Reflection;
using BuildingBlocks.Application.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace SiteIntelligence.Infrastructure.DependencyInjection;

/// <summary>
/// Registro de composição do bounded context SiteIntelligence na raiz WebApi.
/// </summary>
public static class SiteIntelligenceModuleServiceExtensions
{
    /// <summary>
    /// Registra o pipeline in-process do assembly SiteIntelligence.Application.
    /// Persistência, crawl e síntese entram nas subfases seguintes.
    /// </summary>
    /// <param name="services">Coleção de serviços da aplicação.</param>
    /// <param name="configuration">Configuração da aplicação, reservada para opções futuras do módulo.</param>
    /// <returns>A coleção de serviços para encadeamento fluente.</returns>
    public static IServiceCollection AddSiteIntelligenceModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddMessaging(Assembly.Load(new AssemblyName("SiteIntelligence.Application")));

        return services;
    }
}
