using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Infrastructure.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BuildingBlocks.Infrastructure.DependencyInjection;

/// <summary>
/// Registers the Wolverine adapters that implement <see cref="ICommandInvoker"/> and <see cref="IEventPublisher"/>.
/// </summary>
public static class InProcessMessagingServiceCollectionExtensions
{
    /// <summary>
    /// Adds the in-process Wolverine adapters. The host must call <c>UseWolverine</c> separately.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The modified service collection.</returns>
    public static IServiceCollection AddInProcessMessagingAdapters(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddScoped<ICommandInvoker, WolverineCommandInvoker>();
        services.TryAddScoped<IEventPublisher, WolverineEventPublisher>();
        services.TryAddScoped<ICommandBus, CommandBus>();
        return services;
    }
}
