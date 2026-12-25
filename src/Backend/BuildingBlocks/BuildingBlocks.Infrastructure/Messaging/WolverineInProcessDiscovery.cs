using System.Reflection;
using JasperFx.CodeGeneration;
using JasperFx.CodeGeneration.Model;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// Configura o Wolverine como mediador in-process: descobre handlers <c>Handle</c> e ignora consumidores MassTransit.
/// </summary>
public static class WolverineInProcessDiscovery
{
    /// <summary>
    /// Aplica descoberta, roteamento local e modo de geração de código ao host Wolverine.
    /// </summary>
    /// <param name="options">Opções do Wolverine no processo atual.</param>
    /// <param name="environment">Ambiente do host, usado para escolher compilação dinâmica ou código pré-gerado.</param>
    /// <param name="handlerAssemblies">Assemblies de Application que contêm handlers de comando, consulta e evento.</param>
    public static void Configure(
        WolverineOptions options,
        IHostEnvironment environment,
        params Assembly[] handlerAssemblies)
    {
        ArgumentNullException.ThrowIfNull(environment);
        Configure(options, environment.IsProduction(), handlerAssemblies);
    }

    /// <summary>
    /// Aplica descoberta in-process com compilação dinâmica, adequado a testes.
    /// </summary>
    /// <param name="options">Opções do Wolverine no processo atual.</param>
    /// <param name="handlerAssemblies">Assemblies que contêm handlers.</param>
    public static void Configure(WolverineOptions options, params Assembly[] handlerAssemblies)
        => Configure(options, isProduction: false, handlerAssemblies);

    private static void Configure(
        WolverineOptions options,
        bool isProduction,
        params Assembly[] handlerAssemblies)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.Discovery.CustomizeHandlerDiscovery(query =>
        {
            query.Excludes.WithNameSuffix("Consumer");
            query.Includes.WithCondition(
                "Handlers públicos com método Handle",
                type => type.IsPublic
                    && type is { IsClass: true, IsAbstract: false }
                    && type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                        .Any(method => method.Name == "Handle" && method.GetParameters().Length >= 1));
        });

        foreach (var assembly in handlerAssemblies.Where(assembly => assembly is not null).Distinct())
        {
            options.Discovery.IncludeAssembly(assembly);
        }

        options.Policies.DisableConventionalLocalRouting();
        options.ServiceLocationPolicy = ServiceLocationPolicy.AlwaysAllowed;
        options.CodeGeneration.TypeLoadMode = isProduction
            ? TypeLoadMode.Static
            : TypeLoadMode.Dynamic;
    }
}
