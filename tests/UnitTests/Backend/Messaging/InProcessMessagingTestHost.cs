using BuildingBlocks.Application.DependencyInjection;
using BuildingBlocks.Infrastructure.DependencyInjection;
using BuildingBlocks.Infrastructure.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace UnitTests.Backend.Messaging;

/// <summary>
/// Host de teste que sobe o Wolverine in-process e o <c>ICommandBus</c>.
/// </summary>
internal static class InProcessMessagingTestHost
{
    /// <summary>
    /// Cria e inicia um host com descoberta de handlers no assembly informado.
    /// </summary>
    /// <param name="handlerAssemblyMarker">Tipo do assembly que contém handlers.</param>
    /// <param name="configure">Configuração adicional de serviços.</param>
    /// <returns>Host iniciado.</returns>
    public static Task<IHost> StartAsync(Type handlerAssemblyMarker, Action<IServiceCollection>? configure = null)
        => StartAsync([handlerAssemblyMarker], configure);

    /// <summary>
    /// Cria e inicia um host com descoberta de handlers nos assemblies informados.
    /// </summary>
    /// <param name="handlerAssemblyMarkers">Tipos cujos assemblies contêm handlers.</param>
    /// <param name="configure">Configuração adicional de serviços.</param>
    /// <param name="additionalHandlerTypes">Tipos de handler extras descobertos pelo Wolverine.</param>
    /// <returns>Host iniciado.</returns>
    public static async Task<IHost> StartAsync(
        IReadOnlyList<Type> handlerAssemblyMarkers,
        Action<IServiceCollection>? configure = null,
        IReadOnlyList<Type>? additionalHandlerTypes = null)
    {
        ArgumentNullException.ThrowIfNull(handlerAssemblyMarkers);
        if (handlerAssemblyMarkers.Count == 0)
        {
            throw new ArgumentException("Informe ao menos um tipo marcador de assembly.", nameof(handlerAssemblyMarkers));
        }

        var assemblies = handlerAssemblyMarkers.Select(marker => marker.Assembly).Distinct().ToArray();
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = Environments.Development
        });
        builder.UseWolverine(opts =>
        {
            WolverineInProcessDiscovery.Configure(opts, assemblies);
            if (additionalHandlerTypes is not null)
            {
                foreach (var handlerType in additionalHandlerTypes)
                {
                    opts.Discovery.IncludeType(handlerType);
                }
            }
        });
        builder.Services.AddMessaging(assemblies);
        builder.Services.AddInProcessMessagingAdapters();
        configure?.Invoke(builder.Services);
        var host = builder.Build();
        await host.StartAsync();
        return host;
    }
}
