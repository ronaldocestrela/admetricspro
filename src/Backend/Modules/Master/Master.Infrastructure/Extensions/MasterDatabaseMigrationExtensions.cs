using BuildingBlocks.Application.Persistence;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Infrastructure.DependencyInjection;
using BuildingBlocks.Infrastructure.Security;
using Master.Application.Abstractions;
using Master.Application.Billing.Payments;
using Master.Application.Repositories;
using Master.Application.Services;
using Master.Infrastructure.Payments;
using Master.Infrastructure.Persistence;
using Master.Infrastructure.Repositories;
using Master.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using BuildingBlocks.Application.Messaging;

namespace Master.Infrastructure.Extensions;

/// <summary>
/// Extension methods for registering and applying master database migrations and catalog persistence.
/// </summary>
public static class MasterDatabaseMigrationExtensions
{
    private static readonly string DefaultEncryptionKey = Convert.ToBase64String(new byte[32]
    {
        1, 2, 3, 4, 5, 6, 7, 8,
        9, 10, 11, 12, 13, 14, 15, 16,
        17, 18, 19, 20, 21, 22, 23, 24,
        25, 26, 27, 28, 29, 30, 31, 32
    });

    /// <summary>
    /// Registers the master catalog database and its related persistence services with connection string.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="connectionString">The master catalog SQL Server connection string.</param>
    /// <param name="encryptionKey">Optional AES-256 base64 encryption key.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddMasterCatalog(
        this IServiceCollection services,
        string connectionString,
        string? encryptionKey = null)
    {
        services.AddDbContext<MasterDbContext>(options =>
        {
            options.UseSqlServer(connectionString, sqlOptions =>
            {
                sqlOptions.MigrationsAssembly(typeof(MasterDbContext).Assembly.FullName);
            });
            options.ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));
        });

        services.AddMasterMessagingStores<MasterDbContext>();

        services.AddSingleton<IEncryptionService>(_ => new AesEncryptionService(encryptionKey ?? DefaultEncryptionKey));
        services.AddScoped<IMasterDatabaseMigrationRunner, MasterDatabaseMigrationRunner>();
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<ITenantReadOnlyRepository, TenantReadOnlyRepository>();
        services.AddScoped<ITenantNotificationLogRepository, TenantNotificationLogRepository>();
        services.AddScoped<IPlanRepository, PlanRepository>();
        services.AddScoped<IPlanReadOnlyRepository, PlanReadOnlyRepository>();
        services.AddScoped<ITenantProvisioningService, TenantProvisioningService>();
        services.AddScoped<ITenantOperationalSchemaMigrator, TenantOperationalSchemaMigrator>();
        services.AddScoped<BuildingBlocks.Application.MultiTenancy.ITenantConnectionResolver, CachedTenantConnectionResolver>();
        services.AddScoped<BuildingBlocks.Application.MultiTenancy.ITenantCustomDomainResolver, TenantCustomDomainResolver>();
        services.AddScoped<IImpersonationSessionRepository, ImpersonationSessionRepository>();
        services.AddScoped<IImpersonationTokenService, JwtImpersonationTokenService>();
        services.AddMemoryCache();
        services.AddSecurityServices();
        services.AddScoped<Master.Application.Auditing.IMasterAuditRepository, MasterAuditRepository>();
        services.AddScoped<Master.Application.Auditing.IMasterAuditService, Master.Application.Auditing.MasterAuditService>();
        services.AddTransient(typeof(BuildingBlocks.Application.Behaviors.ICommandPipelineBehavior<,>), typeof(Master.Application.Auditing.AuditImpersonationBehavior<,>));
        services.AddScoped<Master.Application.Integrations.Repositories.IApiQuotaRepository, ApiQuotaRepository>();
        services.AddScoped<Master.Application.Integrations.Repositories.ITenantApiConnectionRepository, TenantApiConnectionRepository>();
        services.AddScoped<Master.Application.Integrations.Services.IApiQuotaTrackerService, Master.Infrastructure.Integrations.InMemoryApiQuotaTracker>();
        services.AddScoped<Master.Application.FeatureFlags.Repositories.IFeatureFlagRepository, FeatureFlagRepository>();
        services.AddScoped<Master.Application.FeatureFlags.Services.IFeatureFlagService, Master.Application.FeatureFlags.Services.FeatureFlagService>();
        services.AddScoped<Master.Application.Emails.ITransactionalEmailTemplateRenderer, Master.Application.Emails.TransactionalEmailTemplateRenderer>();
        services.AddScoped<Master.Application.Billing.Trial.ITrialNotificationEngineService, Master.Application.Billing.Trial.TrialNotificationEngineService>();
        services.AddScoped<BuildingBlocks.Application.Messaging.IDomainEventHandler<Master.Domain.Tenants.Events.TenantProvisionedEvent>, Master.Application.Tenants.Events.TenantProvisionedSendWelcomeEmailEventHandler>();
        services.AddScoped<ITenantPaymentTransactionRepository, TenantPaymentTransactionRepository>();
        services.AddScoped<IPaymentGatewayService, InMemoryPaymentGateway>();
        services.AddScoped<BuildingBlocks.Application.Messaging.IDomainEventHandler<Master.Domain.Tenants.Events.TenantSubscriptionActivatedDomainEvent>, Master.Application.Billing.Checkout.Events.TenantSubscriptionActivatedSendConfirmationEmailHandler>();
        services.AddOptions<Master.Infrastructure.Payments.AsaasOptions>()
            .BindConfiguration(Master.Infrastructure.Payments.AsaasOptions.SectionName);

        // Registros de Identidade do ASP.NET Core Identity e Autenticação do Backoffice
        services.AddDataProtection();
        services.AddIdentityCore<Master.Infrastructure.Identity.MasterUser>(options =>
        {
            options.Password.RequireDigit = true;
            options.Password.RequiredLength = 8;
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequireUppercase = true;
            options.Password.RequireLowercase = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        })
        .AddRoles<Master.Infrastructure.Identity.MasterRole>()
        .AddEntityFrameworkStores<MasterDbContext>()
        .AddDefaultTokenProviders();

        services.AddOptions<Master.Infrastructure.Configuration.SuperAdminSeedOptions>()
            .BindConfiguration(Master.Infrastructure.Configuration.SuperAdminSeedOptions.SectionName);

        services.AddScoped<Master.Application.Users.Services.IBackofficeAuthService, MasterBackofficeAuthService>();
        services.AddScoped<Master.Application.Users.Services.IMasterIdentitySeeder, MasterIdentitySeeder>();

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        return services;
    }

    /// <summary>
    /// Registers the background dunning service and its configuration options.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Optional configuration delegate for dunning options.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddDunningBackgroundService(
        this IServiceCollection services,
        Action<DunningOptions>? configure = null)
    {
        if (configure != null)
        {
            services.Configure(configure);
        }
        else
        {
            services.AddOptions<DunningOptions>();
        }

        services.AddHostedService<DunningBackgroundService>();
        return services;
    }

    /// <summary>
    /// Registers the hosted trial lifecycle notification background service.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Optional configuration delegate for trial notice options.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddTrialNoticeBackgroundService(
        this IServiceCollection services,
        Action<TrialNoticeOptions>? configure = null)
    {
        if (configure != null)
        {
            services.Configure(configure);
        }
        else
        {
            services.AddOptions<TrialNoticeOptions>();
        }

        services.AddHostedService<TrialNoticeBackgroundService>();
        return services;
    }

    /// <summary>
    /// Registers the master database migration runner in the service collection.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddMasterDatabaseMigration(this IServiceCollection services)
    {
        services.AddScoped<IMasterDatabaseMigrationRunner, MasterDatabaseMigrationRunner>();
        return services;
    }

    /// <summary>
    /// Applies pending master database migrations on the host application during startup.
    /// </summary>
    /// <param name="host">The application host.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A result indicating success or migration failure.</returns>
    public static async Task<Result> ApplyMasterDatabaseMigrationsAsync(
        this IHost host,
        CancellationToken cancellationToken = default)
    {
        using var scope = host.Services.CreateScope();
        var runner = scope.ServiceProvider.GetRequiredService<IMasterDatabaseMigrationRunner>();
        var migrationResult = await runner.ApplyMigrationsAsync(cancellationToken);
        if (migrationResult.IsFailure)
        {
            return migrationResult;
        }

        var seeder = scope.ServiceProvider.GetService<Master.Application.Users.Services.IMasterIdentitySeeder>();
        if (seeder != null)
        {
            var seedResult = await seeder.SeedSuperAdminAsync(cancellationToken);
            if (seedResult.IsFailure)
            {
                return seedResult;
            }
        }

        return Result.Success();
    }
}

/// <summary>
/// Hosted service that automatically applies master database migrations on application startup.
/// </summary>
public sealed class MasterDatabaseMigrationHostedService : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<MasterDatabaseMigrationHostedService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="MasterDatabaseMigrationHostedService"/> class.
    /// </summary>
    /// <param name="serviceProvider">Root service provider.</param>
    /// <param name="logger">Logger instance.</param>
    public MasterDatabaseMigrationHostedService(
        IServiceProvider serviceProvider,
        ILogger<MasterDatabaseMigrationHostedService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting automated master database migrations via hosted service...");
        using var scope = _serviceProvider.CreateScope();
        var runner = scope.ServiceProvider.GetRequiredService<IMasterDatabaseMigrationRunner>();
        var result = await runner.ApplyMigrationsAsync(cancellationToken);

        if (result.IsFailure)
        {
            _logger.LogError("Automated master database migration failed: {ErrorCode} - {ErrorMessage}",
                result.Error.Code, result.Error.Description);
            throw new InvalidOperationException($"Master database migration failed: {result.Error.Description}");
        }

        _logger.LogInformation("Automated master database migrations completed successfully.");
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
