using System.Reflection;
using BuildingBlocks.Application.Behaviors;
using BuildingBlocks.Application.Messaging;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BuildingBlocks.Application.DependencyInjection;

/// <summary>
/// Provides extension methods for registering in-memory messaging and validation pipeline behaviors.
/// </summary>
public static class MessagingServiceCollectionExtensions
{
    /// <summary>
    /// Registers FluentValidation validators and the Result pipeline behaviors from the specified assemblies.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="assemblies">The assemblies to scan for handlers, validators, and notifications.</param>
    /// <returns>The modified service collection.</returns>
    public static IServiceCollection AddMessaging(
        this IServiceCollection services,
        params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(services);

        var targetAssemblies = assemblies is { Length: > 0 }
            ? assemblies.Distinct().ToArray()
            : [Assembly.GetCallingAssembly()];

        services.AddLogging();
        services.AddValidatorsFromAssemblies(targetAssemblies, includeInternalTypes: true);
        services.AddTransient(typeof(ICommandPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.TryAddCommandBus();

        return services;
    }

    /// <summary>
    /// Registers the in-process command bus when an <see cref="ICommandInvoker"/> is already available.
    /// </summary>
    /// <param name="services">The service collection.</param>
    public static void TryAddCommandBus(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddScoped<ICommandBus, CommandBus>();
    }
}
