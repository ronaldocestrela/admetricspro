using System.Reflection;
using BuildingBlocks.Application.DependencyInjection;
using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Options;
using SocialPublishing.Application.Planning;
using SocialPublishing.Application.Planning.Agent;
using SocialPublishing.Infrastructure.Ai;
using SocialPublishing.Infrastructure.Media;
using SocialPublishing.Infrastructure.Publishing;
using SocialPublishing.Infrastructure.Insights;
using SocialPublishing.Infrastructure.OAuth;
using SocialPublishing.Infrastructure.Persistence;
using SocialPublishing.Infrastructure.Persistence.Repositories;
using SocialPublishing.Infrastructure.Security;

namespace SocialPublishing.Infrastructure.DependencyInjection;

/// <summary>
/// Registro de composição do bounded context SocialPublishing na raiz WebApi.
/// </summary>
public static class SocialPublishingModuleServiceExtensions
{
    /// <summary>
    /// Registra validadores FluentValidation e behaviors do módulo SocialPublishing.
    /// </summary>
    /// <param name="services">Coleção de serviços da aplicação.</param>
    /// <param name="configuration">Configuração da aplicação (reservada para opções futuras do módulo).</param>
    /// <returns>A coleção de serviços para encadeamento fluente.</returns>
    public static IServiceCollection AddSocialPublishingModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddMessaging(Assembly.Load(new AssemblyName("SocialPublishing.Application")));

        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<SocialPublishingDbContextFactory>();
        services.AddScoped<ITenantDbContextFactory<SocialPublishingDbContext>>(sp =>
            sp.GetRequiredService<SocialPublishingDbContextFactory>());
        services.AddScoped<SocialPublishingDbContextAccessor>();
        services.AddScoped<IOrganicConnectionRepository, OrganicConnectionRepository>();
        services.AddScoped<IOrganicPostRepository, OrganicPostRepository>();
        services.AddScoped<IOrganicMediaAssetRepository, OrganicMediaAssetRepository>();
        services.AddScoped<OrganicMediaVolumeCopier>();
        services.AddScoped<IBrandVoiceRepository, BrandVoiceRepository>();
        services.AddScoped<IEditorialPlanGenerationRepository, EditorialPlanGenerationRepository>();
        services.AddScoped<IPublicationJobRepository, PublicationJobRepository>();
        services.AddScoped<IOrganicSlotForwarder, OrganicSlotForwarder>();
        services.AddScoped<IOrganicPublicationClaimReclaimer, OrganicPublicationClaimReclaimer>();
        services.Configure<SocialPublishingDispatchOptions>(configuration.GetSection(SocialPublishingDispatchOptions.SectionName));
        services.AddScoped<IApprovalLinkRepository, ApprovalLinkRepository>();
        services.AddScoped<IPaidBoostSuggestionRepository, PaidBoostSuggestionRepository>();
        services.AddScoped<IContentIdeaPackGenerationRepository, ContentIdeaPackGenerationRepository>();
        services.AddScoped<IContentIdeaPackRepository, ContentIdeaPackRepository>();
        services.AddScoped<IContentIdeaPackMaterializationRepository, ContentIdeaPackMaterializationRepository>();
        services.AddScoped<IGeneratedCarouselSlideCheckpointRepository, GeneratedCarouselSlideCheckpointRepository>();
        services.AddScoped<ISocialPublishingUnitOfWork, SocialPublishingUnitOfWork>();
        services.AddScoped<ISocialUserInitiatedJobCommitter, SocialUserInitiatedJobCommitter>();
        services.AddScoped<ISocialPublishingSchemaMigrator, SocialPublishingSchemaMigrator>();

        ConfigureOrganicOAuth(services, configuration);
        ConfigureOrganicPublish(services, configuration);
        ConfigureOrganicMedia(services, configuration);
        ConfigureSocialAi(services, configuration);
        ConfigureSocialImageAi(services, configuration);
        ConfigureSocialVideoAi(services, configuration);

        return services;
    }

    private static void ConfigureOrganicPublish(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<OrganicPublishOptions>(configuration.GetSection(OrganicPublishOptions.SectionName));
        services.AddSingleton(sp =>
        {
            var options = sp.GetRequiredService<IOptions<OrganicPublishOptions>>().Value;
            return new Domain.Publishing.OrganicPublishRateLimitPolicy(
                options.BaseDelayMs,
                options.MaxDelayMs,
                options.MaxAttempts);
        });
    }

    private static void ConfigureSocialAi(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<SocialAiOptions>(options =>
        {
            configuration.GetSection(SocialAiOptions.SectionName).Bind(options);
            options.ApiKey = configuration["SOCIAL_AI_API_KEY"] ?? options.ApiKey;
            options.BaseUrl = configuration["SOCIAL_AI_BASE_URL"] ?? options.BaseUrl;
            options.Model = configuration["SOCIAL_AI_MODEL"] ?? options.Model;
        });

        services.AddHttpClient<ISocialCreativeGenerator, HttpSocialCreativeGenerator>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<SocialAiOptions>>().Value;
            if (!string.IsNullOrWhiteSpace(options.BaseUrl))
            {
                client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
            }

            if (options.TimeoutSeconds > 0)
            {
                client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            }
        }).RemoveAllLoggers();

        services.AddHttpClient<IEditorialPlanningAgent, HttpEditorialPlanningAgent>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<SocialAiOptions>>().Value;
            if (!string.IsNullOrWhiteSpace(options.BaseUrl))
            {
                client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
            }

            if (options.TimeoutSeconds > 0)
            {
                client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            }
        }).RemoveAllLoggers();

        services.AddHttpClient<ISocialIdeationAgent, HttpSocialIdeationAgent>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<SocialAiOptions>>().Value;
            if (!string.IsNullOrWhiteSpace(options.BaseUrl))
            {
                client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
            }

            if (options.TimeoutSeconds > 0)
            {
                client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            }
        }).RemoveAllLoggers();

        services.AddScoped<EditorialPlanningDossierBuilder>();
        services.TryAddScoped<IEditorialPlanningAgentPolicy, DisabledEditorialPlanningAgentPolicy>();
        services.AddScoped<EditorialPlanSlotsResolver>();
    }

    private static void ConfigureSocialImageAi(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<SocialImageAiOptions>(options =>
        {
            configuration.GetSection(SocialImageAiOptions.SectionName).Bind(options);
            options.ApiKey = configuration["SOCIAL_IMAGE_AI_API_KEY"] ?? options.ApiKey;
            options.BaseUrl = configuration["SOCIAL_IMAGE_AI_BASE_URL"] ?? options.BaseUrl;
            options.Model = configuration["SOCIAL_IMAGE_AI_MODEL"] ?? options.Model;
            options.ImageSize = configuration["SOCIAL_IMAGE_AI_IMAGE_SIZE"] ?? options.ImageSize;
        });

        services.AddHttpClient<ISocialImageGenerator, HttpGeminiImageGenerator>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<SocialImageAiOptions>>().Value;
            if (!string.IsNullOrWhiteSpace(options.BaseUrl))
            {
                client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
            }

            if (options.TimeoutSeconds > 0)
            {
                client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            }
        }).RemoveAllLoggers();
    }

    private static void ConfigureSocialVideoAi(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<SocialVideoAiOptions>(options =>
        {
            configuration.GetSection(SocialVideoAiOptions.SectionName).Bind(options);
            options.ApiKey = configuration["SOCIAL_VIDEO_AI_API_KEY"] ?? options.ApiKey;
            options.BaseUrl = configuration["SOCIAL_VIDEO_AI_BASE_URL"] ?? options.BaseUrl;
            options.Model = configuration["SOCIAL_VIDEO_AI_MODEL"] ?? options.Model;
            options.Resolution = configuration["SOCIAL_VIDEO_AI_RESOLUTION"] ?? options.Resolution;
        });

        services.AddHttpClient<ISocialVideoGenerator, HttpGeminiOmniVideoGenerator>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<SocialVideoAiOptions>>().Value;
            if (!string.IsNullOrWhiteSpace(options.BaseUrl))
            {
                client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
            }

            if (options.TimeoutSeconds > 0)
            {
                client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            }
        }).RemoveAllLoggers();
    }

    private static void ConfigureOrganicMedia(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<OrganicMediaOptions>(configuration.GetSection(OrganicMediaOptions.SectionName));

        services.AddSingleton<IOrganicMediaMetadataReader, OrganicMediaHeaderInspector>();
        services.AddSingleton<IMediaProbe, OrganicMediaProbe>();
        services.AddSingleton<IGeneratedFeedImageNormalizer, ImageSharpFeedImageNormalizer>();

        var objectStorageProvider = configuration[$"{ObjectStorageOptions.SectionName}:Provider"] ?? "Local";
        if (string.Equals(objectStorageProvider, "MinIO", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IOrganicMediaStore, ObjectStoreOrganicMediaStore>();
            services.AddSingleton<IBrandLogoStore, ObjectStoreBrandLogoStore>();
        }
        else
        {
            services.AddSingleton<IOrganicMediaStore, LocalOrganicMediaStore>();
            services.AddSingleton<IBrandLogoStore, LocalBrandLogoStore>();
        }

        services.AddOptions<ObjectStorageOptions>()
            .Bind(configuration.GetSection(ObjectStorageOptions.SectionName))
            .Validate(
                o => string.IsNullOrWhiteSpace(o.PublicBaseUrl)
                     || (!string.IsNullOrWhiteSpace(o.PublishUrlSigningKey) && o.PublishUrlSigningKey.Length >= 32),
                "Configure ObjectStorage:PublishUrlSigningKey com pelo menos 32 caracteres quando ObjectStorage:PublicBaseUrl estiver definido.")
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IOrganicMediaPublishTokenService, OrganicMediaPublishTokenService>();
        services.AddSingleton<IOrganicMediaPublicUrlResolver, SignedOrganicMediaPublicUrlResolver>();
        services.AddSingleton<IOrganicPublishJitterProvider, RandomOrganicPublishJitterProvider>();
    }

    private static void ConfigureOrganicOAuth(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<OrganicOAuthOptions>(options =>
        {
            configuration.GetSection(OrganicOAuthOptions.SectionName).Bind(options);
            options.Meta.AppId = configuration["META_APP_ID"] ?? options.Meta.AppId;
            options.Meta.AppSecret = configuration["META_APP_SECRET"] ?? options.Meta.AppSecret;
            options.Meta.GraphApiVersion = configuration["META_GRAPH_API_VERSION"] ?? options.Meta.GraphApiVersion;
        });

        services.AddOptions<OrganicOAuthOptions>()
            .Validate(
                o => !string.IsNullOrWhiteSpace(o.StateSigningKey) &&
                     o.StateSigningKey.Length >= 32 &&
                     !o.StateSigningKey.StartsWith("default", StringComparison.OrdinalIgnoreCase),
                "Configure SocialPublishing:OAuth:StateSigningKey com pelo menos 32 caracteres aleatórios.")
            .ValidateOnStart();

        services.AddSingleton<IOrganicOAuthStateService>(sp =>
        {
            var key = sp.GetRequiredService<IOptions<OrganicOAuthOptions>>().Value.StateSigningKey;
            return new OrganicOAuthStateService(key);
        });

        services.AddHttpClient<MetaInstagramOrganicAdapter>().RemoveAllLoggers();
        services.AddHttpClient<MetaFacebookPageOrganicAdapter>().RemoveAllLoggers();
        services.AddHttpClient<TikTokContentPostingAdapter>().RemoveAllLoggers();

        services.AddHttpClient<IOrganicInsightsReader, HttpOrganicInsightsReader>().RemoveAllLoggers();

        services.AddTransient<IOrganicPlatformAdapter>(sp => sp.GetRequiredService<MetaInstagramOrganicAdapter>());
        services.AddTransient<IOrganicPlatformAdapter>(sp => sp.GetRequiredService<MetaFacebookPageOrganicAdapter>());
        services.AddTransient<IOrganicPlatformAdapter>(sp => sp.GetRequiredService<TikTokContentPostingAdapter>());

        services.AddScoped<IOrganicTokenProtector, OrganicTokenProtector>();
    }
}
