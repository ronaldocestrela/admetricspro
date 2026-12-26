using Master.Application.Services;
using Master.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SocialPublishing.Application.Abstractions;
using WebApi.Infrastructure;

namespace WebApi.Extensions;

/// <summary>
/// Extensões de composição na raiz WebApi para persistência SocialPublishing em tenants.
/// </summary>
public static class SocialPublishingCompositionExtensions
{
/// <summary>
/// Substitui o registro de <see cref="ITenantProvisioningService"/> por um decorator que aplica migrações sociais, de analytics, de agents e de siteintel.
/// </summary>
    /// <param name="services">Coleção de serviços.</param>
    /// <param name="registerTenantMigrationWorker">Quando <see langword="true"/>, registra o hosted service de migração.</param>
    /// <returns>Coleção para encadeamento.</returns>
    public static IServiceCollection AddSocialPublishingTenantPersistenceComposition(
        this IServiceCollection services,
        bool registerTenantMigrationWorker = true)
    {
        var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(ITenantProvisioningService));
        if (descriptor is not null)
        {
            services.Remove(descriptor);
        }

        services.TryAddScoped<TenantProvisioningService>();
        services.AddScoped<ITenantProvisioningService, SocialPublishingTenantProvisioningDecorator>();
        if (registerTenantMigrationWorker)
        {
            services.AddHostedService<Background.SocialPublishingTenantMigrationHostedService>();
        }

        return services;
    }
}
