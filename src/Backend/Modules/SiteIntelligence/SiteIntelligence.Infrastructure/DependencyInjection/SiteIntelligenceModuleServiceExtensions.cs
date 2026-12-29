using System.Reflection;
using BuildingBlocks.Application.DependencyInjection;
using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Options;
using SiteIntelligence.Application.Reports;
using SiteIntelligence.Application.Geo;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Infrastructure.Crawl;
using SiteIntelligence.Infrastructure.Geo;
using SiteIntelligence.Infrastructure.Persistence.Repositories;
using SiteIntelligence.Infrastructure.Reports;
using SiteIntelligence.Infrastructure.Seo;
using SiteIntelligence.Infrastructure.Persistence;

namespace SiteIntelligence.Infrastructure.DependencyInjection;

/// <summary>
/// Registro de composição do bounded context SiteIntelligence na raiz WebApi.
/// </summary>
public static class SiteIntelligenceModuleServiceExtensions
{
    private const int SiteCrawlOptionsDefaultTimeoutSeconds = 10;

    /// <summary>
    /// Registra o pipeline in-process, a persistência do schema siteintel, o migrador, o crawl, o extrator HTML, os avaliadores SEO e GEO, o PageSpeed e a síntese SiteAi.
    /// </summary>
    /// <param name="services">Coleção de serviços da aplicação.</param>
    /// <param name="configuration">Configuração da aplicação, inclusive as seções <c>SiteCrawl</c>, <c>PageSpeed</c> e <c>SiteAi</c>.</param>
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
        services.AddScoped<ISiteCrawlSnapshotRepository, SiteCrawlSnapshotRepository>();
        services.AddScoped<ISiteReportStore, SiteReportStore>();
        services.AddScoped<ISiteCrawlSnapshotStore, ObjectStoreSiteCrawlSnapshotStore>();
        services.AddScoped<ISiteIntelligenceUnitOfWork, SiteIntelligenceUnitOfWork>();
        services.AddScoped<ISiteIntelligenceSchemaMigrator, SiteIntelligenceSchemaMigrator>();
        services.TryAddSingleton(TimeProvider.System);

        services.Configure<SiteCrawlOptions>(configuration.GetSection(SiteCrawlOptions.SectionName));
        services.AddHttpClient<ISiteCrawler, HttpSiteCrawler>((sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<SiteCrawlOptions>>().Value;
                var timeoutSeconds = options.RequestTimeoutSeconds > 0
                    ? options.RequestTimeoutSeconds
                    : SiteCrawlOptionsDefaultTimeoutSeconds;
                client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
            })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = false,
            })
            .RemoveAllLoggers();

        services.AddSingleton<IHtmlPageExtractor, AngleSharpHtmlPageExtractor>();
        services.AddScoped<ISeoFindingEvaluator, SeoFindingEvaluator>();
        services.AddScoped<IGeoFindingEvaluator, GeoFindingEvaluator>();
        services.Configure<PageSpeedOptions>(configuration.GetSection(PageSpeedOptions.SectionName));
        services.AddHttpClient<IPageSpeedClient, HttpPageSpeedClient>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(30);
            })
            .RemoveAllLoggers();

        services.Configure<SiteAiOptions>(options =>
        {
            configuration.GetSection(SiteAiOptions.SectionName).Bind(options);
            options.ApiKey = configuration["SITE_AI_API_KEY"] ?? options.ApiKey;
            options.BaseUrl = configuration["SITE_AI_BASE_URL"] ?? options.BaseUrl;
            options.Model = configuration["SITE_AI_MODEL"] ?? options.Model;
        });
        services.AddSingleton<ISiteReportPdfGenerator, PeachPdfSiteReportPdfGenerator>();

        services.AddHttpClient<ISeoReportSummarizer, HttpSeoReportSummarizer>((sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<SiteAiOptions>>().Value;
                if (!string.IsNullOrWhiteSpace(options.BaseUrl))
                {
                    client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
                }

                var timeoutSeconds = options.TimeoutSeconds > 0 ? options.TimeoutSeconds : 30;
                client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
            })
            .RemoveAllLoggers();

        services.AddHttpClient<IGeoReportSummarizer, HttpGeoReportSummarizer>((sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<SiteAiOptions>>().Value;
                if (!string.IsNullOrWhiteSpace(options.BaseUrl))
                {
                    client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
                }

                var timeoutSeconds = options.TimeoutSeconds > 0 ? options.TimeoutSeconds : 30;
                client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
            })
            .RemoveAllLoggers();

        return services;
    }
}
