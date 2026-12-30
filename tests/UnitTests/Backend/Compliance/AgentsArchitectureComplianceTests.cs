using System.Reflection;
using System.Xml.Linq;
using BuildingBlocks.Application.Behaviors;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using BuildingBlocks.Application.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace UnitTests.Backend.Compliance;

/// <summary>
/// Suíte de testes automatizados de conformidade arquitetural com o AGENTS.md.
/// Valida guardrails inegociáveis: Pattern Result&lt;T&gt;, limites de contexto do Monólito Modular,
/// suporte obrigatório a CancellationToken e isolamento de persistência.
/// </summary>
public sealed class AgentsArchitectureComplianceTests
{
    private static readonly Assembly DomainAssembly = typeof(Master.Domain.Tenants.Tenant).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(Master.Application.Tenants.Commands.CreateTenant.CreateTenantCommand).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(Master.Infrastructure.Persistence.MasterDbContext).Assembly;
    private static readonly Assembly BuildingBlocksDomainAssembly = typeof(BuildingBlocks.Domain.Primitives.Result).Assembly;
    private static readonly Assembly BuildingBlocksApplicationAssembly = typeof(BuildingBlocks.Application.Behaviors.ValidationBehavior<,>).Assembly;
    private static readonly Assembly TenantsApplicationAssembly = typeof(global::Tenants.Application.Auth.Commands.AuthenticateTenantUser.AuthenticateTenantUserCommand).Assembly;

    /// <summary>
    /// AGENTS.md Seção 1 (Princípio 5) e Seção 3.1:
    /// Todo command handler ou query handler deve retornar Result ou Result&lt;T&gt;.
    /// Proibido retorno de tipos brutos não encapsulados ou fluxo baseado em exceptions.
    /// </summary>
    [Fact]
    public void AllCommandAndQueryHandlers_MustReturnResultOrResultOfT()
    {
        var socialPublishingApplication = SocialPublishingComplianceAssemblyLoader.TryLoad("SocialPublishing.Application");
        socialPublishingApplication.Should().NotBeNull("SocialPublishing.Application deve existir na solution.");

        var agentsApplication = AgentsComplianceAssemblyLoader.Load("Agents.Application");
        var siteIntelligenceApplication = SiteIntelligenceComplianceAssemblyLoader.Load("SiteIntelligence.Application");
        var integrationsApplication = typeof(global::Integrations.Application.DependencyInjection.IntegrationsApplicationServiceExtensions).Assembly;
        var analyticsApplication = typeof(global::Analytics.Application.DependencyInjection.AnalyticsApplicationServiceExtensions).Assembly;
        var automationsApplication = typeof(global::Automations.Application.DependencyInjection.AutomationsApplicationExtensions).Assembly;

        var handlerTypes = ApplicationAssembly.GetExportedTypes()
            .Concat(TenantsApplicationAssembly.GetExportedTypes())
            .Concat(socialPublishingApplication!.GetExportedTypes())
            .Concat(agentsApplication.GetExportedTypes())
            .Concat(siteIntelligenceApplication.GetExportedTypes())
            .Concat(integrationsApplication.GetExportedTypes())
            .Concat(analyticsApplication.GetExportedTypes())
            .Concat(automationsApplication.GetExportedTypes())
            .Where(t => !t.IsAbstract && !t.IsInterface)
            .Where(IsCommandOrQueryHandler)
            .ToList();

        handlerTypes.Should().NotBeEmpty("A camada de aplicação deve conter handlers de comando e consulta.");

        var nonResultHandlers = new List<string>();

        foreach (var handler in handlerTypes)
        {
            foreach (var handle in handler.GetMethods(BindingFlags.Public | BindingFlags.Instance).Where(m => m.Name == "Handle"))
            {
                var responseType = UnwrapTask(handle.ReturnType);
                var isResult = responseType == typeof(Result) ||
                               (responseType.IsGenericType && responseType.GetGenericTypeDefinition() == typeof(Result<>));

                if (!isResult)
                {
                    nonResultHandlers.Add($"{handler.FullName}.Handle retorna '{handle.ReturnType.FullName}'.");
                }
            }
        }

        nonResultHandlers.Should().BeEmpty(
            $"Todos os handlers devem retornar Result ou Result<T> conforme AGENTS.md Seção 1.5 e 3.1:{Environment.NewLine}{string.Join(Environment.NewLine, nonResultHandlers)}");
    }

    /// <summary>
    /// ADR 0056: nenhum projeto da solution referencia o pacote MediatR.
    /// </summary>
    [Fact]
    public void Solution_MustNotReferenceMediatRPackage()
    {
        var solutionRoot = MessagingBrokerComplianceScanner.ResolveSolutionRootForTests();
        solutionRoot.Should().NotBeNull("AdMetricsPro.sln deve ser encontrado.");

        var violations = Directory.EnumerateFiles(solutionRoot!, "*.csproj", SearchOption.AllDirectories)
            .SelectMany(path =>
            {
                var doc = XDocument.Load(path);
                return doc.Descendants()
                    .Where(e => e.Name.LocalName == "PackageReference")
                    .Select(e => e.Attribute("Include")?.Value ?? string.Empty)
                    .Where(package => package.StartsWith("MediatR", StringComparison.OrdinalIgnoreCase))
                    .Select(package => $"{path}: PackageReference '{package}' proibido pelo ADR 0056.");
            })
            .ToList();

        violations.Should().BeEmpty(string.Join(Environment.NewLine, violations));
    }

    /// <summary>
    /// ADR 0056: Domain, Application e frontends não referenciam WolverineFx.
    /// </summary>
    [Fact]
    public void GuardedProjects_MustNotReferenceWolverineFx()
    {
        var projectPaths = MessagingBrokerComplianceScanner.EnumerateGuardedProjectPaths().ToList();
        projectPaths.Should().NotBeEmpty();

        var violations = new List<string>();
        foreach (var csprojPath in projectPaths)
        {
            var doc = XDocument.Load(csprojPath);
            var packageRefs = doc.Descendants()
                .Where(e => e.Name.LocalName == "PackageReference")
                .Select(e => e.Attribute("Include")?.Value ?? string.Empty);

            foreach (var package in packageRefs)
            {
                if (package.StartsWith("Wolverine", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{csprojPath}: PackageReference '{package}' proibido fora do host e do adaptador.");
                }
            }
        }

        violations.Should().BeEmpty(string.Join(Environment.NewLine, violations));
    }

    private static bool IsCommandOrQueryHandler(Type type)
    {
        return type.GetInterfaces().Any(i =>
            i.IsGenericType &&
            (i.GetGenericTypeDefinition() == typeof(ICommandHandler<>) ||
             i.GetGenericTypeDefinition() == typeof(ICommandHandler<,>) ||
             i.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)));
    }

    private static Type UnwrapTask(Type returnType)
    {
        if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>))
        {
            return returnType.GetGenericArguments()[0];
        }

        return returnType;
    }

    /// <summary>
    /// AGENTS.md Seção 1 (Princípio 2) e Seção 3.3:
    /// O Domínio deve ser puro e independente de detalhes de infraestrutura ou apresentação.
    /// Não deve referenciar Entity Framework, ASP.NET Core ou Infrastructure.
    /// </summary>
    [Theory]
    [InlineData("Master.Domain")]
    [InlineData("BuildingBlocks.Domain")]
    public void DomainLayer_MustNotReferenceInfrastructureOrPresentation(string domainAssemblyName)
    {
        // Arrange
        var assembly = domainAssemblyName == "Master.Domain" ? DomainAssembly : BuildingBlocksDomainAssembly;
        var referencedAssemblies = assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(n => n is not null)
            .ToList();

        // Assert
        referencedAssemblies.Should().NotContain(name => name!.Contains("Infrastructure"),
            $"{domainAssemblyName} não pode depender da camada de Infrastructure.");

        referencedAssemblies.Should().NotContain(name => name!.Contains("EntityFrameworkCore"),
            $"{domainAssemblyName} não pode depender de persistência (EF Core).");

        referencedAssemblies.Should().NotContain(name => name!.Contains("AspNetCore"),
            $"{domainAssemblyName} não pode depender de ASP.NET Core.");
    }

    /// <summary>
    /// AGENTS.md Seção 1 (Princípio 2):
    /// A camada de Aplicação não deve referenciar a camada de Infraestrutura ou WebApi diretamente.
    /// </summary>
    [Theory]
    [InlineData("Master.Application", "Master.Infrastructure")]
    [InlineData("Tenants.Application", "Tenants.Infrastructure")]
    public void ApplicationLayer_MustNotReferenceInfrastructureOrWebApi(string applicationAssemblyName, string forbiddenInfrastructureName)
    {
        // Arrange
        var assembly = applicationAssemblyName == "Master.Application" ? ApplicationAssembly : TenantsApplicationAssembly;
        var referencedAssemblies = assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(n => n is not null)
            .ToList();

        // Assert
        referencedAssemblies.Should().NotContain(name => name!.Contains(forbiddenInfrastructureName),
            $"{applicationAssemblyName} não pode referenciar diretamente {forbiddenInfrastructureName}.");

        referencedAssemblies.Should().NotContain(name => name!.Contains("WebApi"),
            $"{applicationAssemblyName} não pode referenciar WebApi.");
    }

    /// <summary>
    /// AGENTS.md Seção 3.4:
    /// Todo método assíncrono declarado nas interfaces de Repositório deve aceitar CancellationToken obrigatoriamente.
    /// </summary>
    [Fact]
    public void AllRepositoryInterfaces_AsyncMethods_MustAcceptCancellationToken()
    {
        // Arrange
        var socialPublishingApplication = SocialPublishingComplianceAssemblyLoader.TryLoad("SocialPublishing.Application");
        socialPublishingApplication.Should().NotBeNull("SocialPublishing.Application deve existir na solution.");

        var agentsApplication = AgentsComplianceAssemblyLoader.Load("Agents.Application");
        var siteIntelligenceApplication = SiteIntelligenceComplianceAssemblyLoader.Load("SiteIntelligence.Application");

        var repositoryInterfaces = ApplicationAssembly.GetExportedTypes()
            .Concat(BuildingBlocksApplicationAssembly.GetExportedTypes())
            .Concat(socialPublishingApplication!.GetExportedTypes())
            .Concat(agentsApplication.GetExportedTypes())
            .Concat(siteIntelligenceApplication.GetExportedTypes())
            .Where(t => t.IsInterface && t.Name.EndsWith("Repository"))
            .ToList();

        repositoryInterfaces.Should().NotBeEmpty("Devem existir interfaces de repositório na Aplicação.");

        var violatingMethods = new List<string>();

        // Act & Assert
        foreach (var repoInterface in repositoryInterfaces)
        {
            var methods = repoInterface.GetMethods(BindingFlags.Public | BindingFlags.Instance);

            foreach (var method in methods)
            {
                var isAsync = typeof(Task).IsAssignableFrom(method.ReturnType);
                if (!isAsync)
                    continue;

                var hasCancellationToken = method.GetParameters()
                    .Any(p => p.ParameterType == typeof(CancellationToken));

                if (!hasCancellationToken)
                {
                    violatingMethods.Add($"{repoInterface.Name}.{method.Name} não possui parâmetro CancellationToken.");
                }
            }
        }

        violatingMethods.Should().BeEmpty(
            $"Todos os métodos assíncronos em repositórios devem receber CancellationToken (AGENTS.md Seção 3.4):{Environment.NewLine}{string.Join(Environment.NewLine, violatingMethods)}");
    }

    /// <summary>
    /// AGENTS.md Seção 3.4:
    /// As operações de persistência transacional devem expor UnitOfWork.
    /// </summary>
    [Fact]
    public void MasterInfrastructure_MustImplementUnitOfWork()
    {
        // Arrange
        var uowInterface = typeof(BuildingBlocks.Application.Persistence.IUnitOfWork);
        var uowImplementations = InfrastructureAssembly.GetTypes()
            .Where(t => !t.IsAbstract && !t.IsInterface && uowInterface.IsAssignableFrom(t))
            .ToList();

        // Assert
        uowImplementations.Should().NotBeEmpty("Master.Infrastructure deve implementar IUnitOfWork.");
    }

    /// <summary>
    /// Roadmap SocialPublishing Subfase 1.3: Infrastructure expõe unit of work dedicado ao módulo.
    /// </summary>
    [Fact]
    public void SocialPublishingInfrastructure_MustImplementSocialPublishingUnitOfWork()
    {
        var assembly = SocialPublishingComplianceAssemblyLoader.Load("SocialPublishing.Infrastructure");
        var uowInterface = typeof(global::SocialPublishing.Application.Abstractions.ISocialPublishingUnitOfWork);
        var implementations = assembly.GetTypes()
            .Where(t => !t.IsAbstract && !t.IsInterface && uowInterface.IsAssignableFrom(t))
            .ToList();

        implementations.Should().NotBeEmpty("SocialPublishing.Infrastructure deve implementar ISocialPublishingUnitOfWork.");
    }

    /// <summary>
    /// Roadmap SocialPublishing Subfase 1.1: SocialPublishing.Domain permanece puro (somente BuildingBlocks.Domain).
    /// </summary>
    [Fact]
    public void SocialPublishingDomain_MustNotReferenceInfrastructureOrPresentation()
    {
        var assembly = SocialPublishingComplianceAssemblyLoader.Load("SocialPublishing.Domain");
        var referencedAssemblies = assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(n => n is not null)
            .ToList();

        referencedAssemblies.Should().NotContain(name => name!.Contains("Infrastructure"),
            "SocialPublishing.Domain não pode depender da camada de Infrastructure.");
        referencedAssemblies.Should().NotContain(name => name!.Contains("EntityFrameworkCore"),
            "SocialPublishing.Domain não pode depender de persistência (EF Core).");
        referencedAssemblies.Should().NotContain(name => name!.Contains("AspNetCore"),
            "SocialPublishing.Domain não pode depender de ASP.NET Core.");

        var projectReferences = SocialPublishingComplianceAssemblyLoader.GetProjectReferenceAssemblyNames(
            "SocialPublishing.Domain");
        projectReferences.Should().BeEquivalentTo(["BuildingBlocks.Domain"],
            "SocialPublishing.Domain deve referenciar apenas BuildingBlocks.Domain.");
    }

    /// <summary>
    /// Roadmap SocialPublishing Subfase 1.1: Application isolada de Infrastructure, WebApi e outros módulos.
    /// </summary>
    [Fact]
    public void SocialPublishingApplication_MustNotReferenceForbiddenAssemblies()
    {
        var assembly = SocialPublishingComplianceAssemblyLoader.Load("SocialPublishing.Application");
        var referencedAssemblies = assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(n => n is not null)
            .ToList();

        referencedAssemblies.Should().NotContain(name => name!.Contains("SocialPublishing.Infrastructure"),
            "SocialPublishing.Application não pode referenciar SocialPublishing.Infrastructure.");
        referencedAssemblies.Should().NotContain(name => name!.Contains("WebApi"),
            "SocialPublishing.Application não pode referenciar WebApi.");
        referencedAssemblies.Should().NotContain(name => name!.StartsWith("Integrations.", StringComparison.Ordinal),
            "SocialPublishing.Application não pode referenciar Integrations.*.");
        referencedAssemblies.Should().NotContain(name => name!.StartsWith("Analytics.", StringComparison.Ordinal),
            "SocialPublishing.Application não pode referenciar Analytics.*.");
        referencedAssemblies.Should().NotContain(name => name!.Contains("Tenants.Infrastructure"),
            "SocialPublishing.Application não pode referenciar Tenants.Infrastructure.");
        referencedAssemblies.Should().NotContain(name => name!.EndsWith(".Infrastructure", StringComparison.Ordinal),
            "SocialPublishing.Application não pode referenciar *.Infrastructure.");
    }

    /// <summary>
    /// Roadmap SocialPublishing Subfase 1.1: Infrastructure não acopla Integrations nem Analytics.
    /// </summary>
    [Fact]
    public void SocialPublishingInfrastructure_MustNotReferenceIntegrationsOrAnalyticsInfrastructure()
    {
        var assembly = SocialPublishingComplianceAssemblyLoader.Load("SocialPublishing.Infrastructure");
        var referencedAssemblies = assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(n => n is not null)
            .ToList();

        referencedAssemblies.Should().NotContain(name => name!.Contains("Integrations.Infrastructure"),
            "SocialPublishing.Infrastructure não pode referenciar Integrations.Infrastructure.");
        referencedAssemblies.Should().NotContain(name => name!.Contains("Analytics.Infrastructure"),
            "SocialPublishing.Infrastructure não pode referenciar Analytics.Infrastructure.");
    }

    /// <summary>
    /// Subfase 6.3: Integrations.Application referencia apenas SocialPublishing.Contracts entre módulos Social.
    /// </summary>
    [Fact]
    public void IntegrationsApplication_MayReferenceSocialPublishingContractsOnly()
    {
        var assembly = Assembly.Load(new AssemblyName("Integrations.Application"));
        var referencedAssemblies = assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(n => n is not null)
            .ToList();

        referencedAssemblies.Should().NotContain(name => name!.StartsWith("SocialPublishing.Domain", StringComparison.Ordinal));
        referencedAssemblies.Should().NotContain(name => name!.StartsWith("SocialPublishing.Application", StringComparison.Ordinal));
        referencedAssemblies.Should().NotContain(name => name!.StartsWith("SocialPublishing.Infrastructure", StringComparison.Ordinal));
        referencedAssemblies.Should().Contain("SocialPublishing.Contracts");
    }

    /// <summary>
    /// Subfase 6.2: Analytics.Application referencia apenas SocialPublishing.Contracts entre módulos Social.
    /// </summary>
    [Fact]
    public void AnalyticsApplication_MayReferenceSocialPublishingContractsOnly()
    {
        var assembly = Assembly.Load(new AssemblyName("Analytics.Application"));
        var referencedAssemblies = assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(n => n is not null)
            .ToList();

        referencedAssemblies.Should().NotContain(name => name!.StartsWith("SocialPublishing.Domain", StringComparison.Ordinal));
        referencedAssemblies.Should().NotContain(name => name!.StartsWith("SocialPublishing.Application", StringComparison.Ordinal));
        referencedAssemblies.Should().NotContain(name => name!.StartsWith("SocialPublishing.Infrastructure", StringComparison.Ordinal));
        referencedAssemblies.Should().Contain("SocialPublishing.Contracts");
    }

    /// <summary>
    /// Roadmap SocialPublishing Subfase 1.1: Contracts expõe apenas tipos de integração leves sobre BuildingBlocks.
    /// </summary>
    [Fact]
    public void SocialPublishingContracts_MustReferenceOnlyBuildingBlocks()
    {
        var assembly = SocialPublishingComplianceAssemblyLoader.Load("SocialPublishing.Contracts");
        var referencedAssemblies = assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(n => n is not null)
            .ToList();

        var projectReferences = SocialPublishingComplianceAssemblyLoader.GetProjectReferenceAssemblyNames(
            "SocialPublishing.Contracts");
        projectReferences.Should().BeEquivalentTo(["BuildingBlocks.Domain", "BuildingBlocks.Application"],
            "SocialPublishing.Contracts deve referenciar somente BuildingBlocks.Domain e BuildingBlocks.Application.");
    }

    /// <summary>
    /// AGENTS.md Seção 4: WebApp não pode referenciar SocialPublishing.Infrastructure.
    /// </summary>
    [Fact]
    public void WebApp_MustNotReferenceSocialPublishingInfrastructure()
    {
        foreach (var assemblyName in SocialPublishingComplianceAssemblyLoader.RequiredAssemblyNames)
        {
            SocialPublishingComplianceAssemblyLoader.Load(assemblyName);
        }

        var webAppCsprojPath = SocialPublishingComplianceAssemblyLoader.ResolveWebAppProjectPath();
        webAppCsprojPath.Should().NotBeNull("WebApp.csproj deve ser localizado a partir da raiz da solution.");

        var doc = XDocument.Load(webAppCsprojPath!);
        var projectReferences = doc.Descendants()
            .Where(e => e.Name.LocalName == "ProjectReference")
            .Select(e => e.Attribute("Include")?.Value ?? string.Empty)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .ToList();

        projectReferences.Should().NotContain(
            path => path.Contains("SocialPublishing.Infrastructure", StringComparison.OrdinalIgnoreCase),
            "WebApp não pode referenciar SocialPublishing.Infrastructure.");
    }

    /// <summary>
    /// ADR 0052 Fase 2: Domain, Application e frontends não podem referenciar MassTransit, RabbitMQ.Client ou BuildingBlocks.Messaging.
    /// </summary>
    [Fact]
    public void MessagingContractsLayer_MustNotReferenceBrokerPackagesOrMessagingTransportProject()
    {
        var forbiddenPackages = new[] { "MassTransit", "RabbitMQ.Client" };
        var projectPaths = MessagingBrokerComplianceScanner
            .EnumerateGuardedProjectPaths()
            .ToList();

        projectPaths.Should().NotBeEmpty("Deve existir ao menos um projeto Domain/Application ou frontend na solution.");

        var violations = new List<string>();

        foreach (var csprojPath in projectPaths)
        {
            var doc = XDocument.Load(csprojPath);
            var packageRefs = doc.Descendants()
                .Where(e => e.Name.LocalName == "PackageReference")
                .Select(e => e.Attribute("Include")?.Value ?? string.Empty)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .ToList();

            foreach (var package in packageRefs)
            {
                if (forbiddenPackages.Any(f => package.StartsWith(f, StringComparison.OrdinalIgnoreCase)))
                {
                    violations.Add($"{csprojPath}: PackageReference '{package}' proibido nesta fase.");
                }
            }

            var projectRefs = doc.Descendants()
                .Where(e => e.Name.LocalName == "ProjectReference")
                .Select(e => e.Attribute("Include")?.Value ?? string.Empty)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .ToList();

            foreach (var projectRef in projectRefs)
            {
                if (projectRef.Contains("BuildingBlocks.Messaging", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{csprojPath}: ProjectReference '{projectRef}' proibido em Domain/Application/frontend.");
                }
            }
        }

        foreach (var assemblyName in new[]
                 {
                     "BuildingBlocks.Domain",
                     "BuildingBlocks.Application",
                     "Master.Domain",
                     "Master.Application",
                     "Tenants.Application",
                     "Integrations.Domain",
                     "Integrations.Application",
                     "Analytics.Domain",
                     "Analytics.Application",
                     "Automations.Domain",
                     "Automations.Application",
                     "SocialPublishing.Domain",
                     "SocialPublishing.Application",
                     "Agents.Domain",
                     "Agents.Application",
                     "SiteIntelligence.Domain",
                     "SiteIntelligence.Application",
                 })
        {
            var assembly = assemblyName.StartsWith("SiteIntelligence.", StringComparison.Ordinal)
                ? SiteIntelligenceComplianceAssemblyLoader.Load(assemblyName)
                : assemblyName.StartsWith("Agents.", StringComparison.Ordinal)
                    ? AgentsComplianceAssemblyLoader.Load(assemblyName)
                    : SocialPublishingComplianceAssemblyLoader.TryLoad(assemblyName);
            if (assembly is null)
            {
                continue;
            }

            var referenced = assembly.GetReferencedAssemblies()
                .Select(a => a.Name)
                .Where(n => n is not null)
                .ToList();

            foreach (var forbidden in forbiddenPackages)
            {
                if (referenced.Any(r => r!.StartsWith(forbidden, StringComparison.OrdinalIgnoreCase)))
                {
                    violations.Add($"Assembly {assemblyName} referencia '{forbidden}' em tempo de compilação.");
                }
            }
        }

        violations.Should().BeEmpty(
            $"MassTransit e RabbitMQ.Client ficam restritos a BuildingBlocks.Messaging (Fase 3+):{Environment.NewLine}{string.Join(Environment.NewLine, violations)}");
    }

    /// <summary>
    /// ADR 0053 Fase 2: AWSSDK.S3 e AWSSDK.Core só em BuildingBlocks.Infrastructure (cliente real na Fase 3).
    /// </summary>
    [Fact]
    public void ObjectStorageSdk_MustNotBeReferencedOutsideBuildingBlocksInfrastructure()
    {
        var forbiddenPackages = new[] { "AWSSDK.S3", "AWSSDK.Core" };
        var allowedSdkProject = Path.Combine(
            ObjectStorageSdkComplianceScanner.ResolveSolutionRoot() ?? string.Empty,
            "src",
            "Backend",
            "BuildingBlocks",
            "BuildingBlocks.Infrastructure",
            "BuildingBlocks.Infrastructure.csproj");

        var violations = new List<string>();

        foreach (var csprojPath in ObjectStorageSdkComplianceScanner.EnumerateGuardedProjectPaths())
        {
            if (string.Equals(csprojPath, allowedSdkProject, StringComparison.Ordinal))
            {
                continue;
            }

            var doc = XDocument.Load(csprojPath);
            var packageRefs = doc.Descendants()
                .Where(e => e.Name.LocalName == "PackageReference")
                .Select(e => e.Attribute("Include")?.Value ?? string.Empty)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .ToList();

            foreach (var package in packageRefs)
            {
                if (forbiddenPackages.Any(f => package.StartsWith(f, StringComparison.OrdinalIgnoreCase)))
                {
                    violations.Add($"{csprojPath}: PackageReference '{package}' proibido fora de BuildingBlocks.Infrastructure.");
                }
            }
        }

        foreach (var assemblyName in new[]
                 {
                     "BuildingBlocks.Domain",
                     "BuildingBlocks.Application",
                     "Master.Domain",
                     "Master.Application",
                     "Tenants.Application",
                     "Integrations.Domain",
                     "Integrations.Application",
                     "Analytics.Domain",
                     "Analytics.Application",
                     "Automations.Domain",
                     "Automations.Application",
                     "SocialPublishing.Domain",
                     "SocialPublishing.Application",
                     "SocialPublishing.Infrastructure",
                     "Agents.Domain",
                     "Agents.Application",
                     "Agents.Infrastructure",
                     "SiteIntelligence.Domain",
                     "SiteIntelligence.Application",
                     "SiteIntelligence.Infrastructure",
                 })
        {
            var assembly = assemblyName.StartsWith("SiteIntelligence.", StringComparison.Ordinal)
                ? SiteIntelligenceComplianceAssemblyLoader.Load(assemblyName)
                : assemblyName.StartsWith("Agents.", StringComparison.Ordinal)
                    ? AgentsComplianceAssemblyLoader.Load(assemblyName)
                    : SocialPublishingComplianceAssemblyLoader.TryLoad(assemblyName);
            if (assembly is null)
            {
                continue;
            }

            foreach (var referenced in assembly.GetReferencedAssemblies())
            {
                var name = referenced.Name ?? string.Empty;
                if (forbiddenPackages.Any(f => name.StartsWith(f, StringComparison.OrdinalIgnoreCase)))
                {
                    violations.Add($"Assembly {assemblyName} referencia '{name}' em tempo de compilação.");
                }
            }
        }

        violations.Should().BeEmpty(
            $"AWSSDK fica restrito a BuildingBlocks.Infrastructure (roadmap MinIO Fase 2):{Environment.NewLine}{string.Join(Environment.NewLine, violations)}");
    }

    /// <summary>
    /// Roadmap SocialPublishing Subfase 1.1: AddSocialPublishingModule registra MediatR via AddMessaging (ValidationBehavior).
    /// </summary>
    [Fact]
    public void AddSocialPublishingModule_RegistersMessagingPipeline()
    {
        var infrastructureAssembly = SocialPublishingComplianceAssemblyLoader.Load("SocialPublishing.Infrastructure");
        var extensionType = infrastructureAssembly.GetExportedTypes()
            .FirstOrDefault(t => t is { IsClass: true, IsSealed: true, IsAbstract: true }
                                 && t.Name == "SocialPublishingModuleServiceExtensions");
        extensionType.Should().NotBeNull("SocialPublishing.Infrastructure deve expor SocialPublishingModuleServiceExtensions.");

        var method = extensionType!.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m => m.Name == "AddSocialPublishingModule");
        method.Should().NotBeNull("AddSocialPublishingModule deve existir.");

        var parameters = method!.GetParameters();
        parameters.Should().HaveCount(2);
        parameters[0].ParameterType.Should().Be(typeof(IServiceCollection));
        parameters[1].ParameterType.Should().Be(typeof(IConfiguration));
        method.ReturnType.Should().Be(typeof(IServiceCollection));

        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();
        method.Invoke(null, [services, configuration]);

        services.Should().Contain(sd =>
            sd.ServiceType.IsGenericType &&
            sd.ServiceType.GetGenericTypeDefinition() == typeof(ICommandPipelineBehavior<,>) &&
            sd.ImplementationType != null &&
            sd.ImplementationType.IsGenericType &&
            sd.ImplementationType.GetGenericTypeDefinition() == typeof(ValidationBehavior<,>));
        services.Should().Contain(sd => sd.ServiceType == typeof(ICommandBus));
        services.Should().NotContain(sd => sd.ServiceType.FullName == "MediatR.IMediator");
    }

    /// <summary>
    /// Roadmap Agents Subfase 1.1: Agents.Domain permanece puro (somente BuildingBlocks.Domain).
    /// </summary>
    [Fact]
    public void AgentsDomain_MustNotReferenceInfrastructureOrPresentation()
    {
        var assembly = AgentsComplianceAssemblyLoader.Load("Agents.Domain");
        var referencedAssemblies = assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(n => n is not null)
            .ToList();

        referencedAssemblies.Should().NotContain(name => name!.Contains("Infrastructure"),
            "Agents.Domain não pode depender da camada de Infrastructure.");
        referencedAssemblies.Should().NotContain(name => name!.Contains("EntityFrameworkCore"),
            "Agents.Domain não pode depender de persistência (EF Core).");
        referencedAssemblies.Should().NotContain(name => name!.Contains("AspNetCore"),
            "Agents.Domain não pode depender de ASP.NET Core.");
        referencedAssemblies.Should().NotContain(name => name!.Contains("MassTransit"),
            "Agents.Domain não pode depender de MassTransit.");
        referencedAssemblies.Should().NotContain(name => name!.Contains("RabbitMQ.Client"),
            "Agents.Domain não pode depender de RabbitMQ.Client.");
        referencedAssemblies.Should().NotContain(name => name!.Contains("AWSSDK"),
            "Agents.Domain não pode depender de AWSSDK.");

        var projectReferences = AgentsComplianceAssemblyLoader.GetProjectReferenceAssemblyNames("Agents.Domain");
        projectReferences.Should().BeEquivalentTo(["BuildingBlocks.Domain"],
            "Agents.Domain deve referenciar apenas BuildingBlocks.Domain.");
    }

    /// <summary>
    /// Roadmap Agents Subfase 1.1: Application isolada de Infrastructure, WebApi e outros módulos.
    /// </summary>
    [Fact]
    public void AgentsApplication_MustNotReferenceForbiddenAssemblies()
    {
        var assembly = AgentsComplianceAssemblyLoader.Load("Agents.Application");
        var referencedAssemblies = assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(n => n is not null)
            .ToList();

        referencedAssemblies.Should().NotContain(name => name!.Contains("Agents.Infrastructure"),
            "Agents.Application não pode referenciar Agents.Infrastructure.");
        referencedAssemblies.Should().NotContain(name => name!.Contains("WebApi"),
            "Agents.Application não pode referenciar WebApi.");
        referencedAssemblies.Should().NotContain(name => name!.StartsWith("Integrations.", StringComparison.Ordinal),
            "Agents.Application não pode referenciar Integrations.*.");
        referencedAssemblies.Should().NotContain(name => name!.StartsWith("Analytics.", StringComparison.Ordinal),
            "Agents.Application não pode referenciar Analytics.*.");
        referencedAssemblies.Should().NotContain(name => name!.Contains("SocialPublishing.Infrastructure"),
            "Agents.Application não pode referenciar SocialPublishing.Infrastructure.");
        referencedAssemblies.Should().NotContain(name => name!.Contains("Tenants.Infrastructure"),
            "Agents.Application não pode referenciar Tenants.Infrastructure.");
        referencedAssemblies.Should().NotContain(name => name!.EndsWith(".Infrastructure", StringComparison.Ordinal),
            "Agents.Application não pode referenciar *.Infrastructure.");

        var projectReferences = AgentsComplianceAssemblyLoader.GetProjectReferenceAssemblyNames("Agents.Application");
        projectReferences.Should().BeEquivalentTo(
            ["Agents.Domain", "Agents.Contracts", "BuildingBlocks.Application"],
            "Agents.Application deve referenciar Domain, Contracts e BuildingBlocks.Application.");
    }

    /// <summary>
    /// Roadmap 01 Fase 5: o builder do pacote de estratégia não referencia repositórios de Analytics, Social ou SiteIntelligence.
    /// </summary>
    [Fact]
    public void StrategyDossierBuilder_MustNotDependOnForeignRepositories()
    {
        var assembly = AgentsComplianceAssemblyLoader.Load("Agents.Application");
        var builder = assembly.GetTypes().FirstOrDefault(type => type.Name == "StrategyDossierBuilder");
        builder.Should().NotBeNull("StrategyDossierBuilder deve existir em Agents.Application.");

        var referenced = builder!.GetConstructors()
            .SelectMany(ctor => ctor.GetParameters())
            .Select(parameter => parameter.ParameterType.FullName ?? parameter.ParameterType.Name)
            .Concat(builder.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
                .Select(field => field.FieldType.FullName ?? field.FieldType.Name))
            .ToList();

        referenced.Should().NotContain(name => name.Contains("Analytics.", StringComparison.Ordinal));
        referenced.Should().NotContain(name => name.Contains("SocialPublishing.", StringComparison.Ordinal));
        referenced.Should().NotContain(name => name.Contains("SiteIntelligence.", StringComparison.Ordinal));
        referenced.Should().NotContain(name => name.Contains("Integrations.", StringComparison.Ordinal));
        referenced.Should().NotContain(name => name.Contains("Repository", StringComparison.Ordinal));
    }

    /// <summary>
    /// Roadmap 01 Fase 5: Agents.Application não referencia SiteIntelligence.
    /// </summary>
    [Fact]
    public void AgentsApplication_MustNotReferenceSiteIntelligence()
    {
        var assembly = AgentsComplianceAssemblyLoader.Load("Agents.Application");
        assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .Should().NotContain(name => name != null && name.StartsWith("SiteIntelligence.", StringComparison.Ordinal));
    }

    /// <summary>
    /// Roadmap Agents Subfase 1.1: Contracts expõe apenas tipos de integração leves sobre BuildingBlocks.
    /// </summary>
    [Fact]
    public void AgentsContracts_MustReferenceOnlyBuildingBlocks()
    {
        AgentsComplianceAssemblyLoader.Load("Agents.Contracts");

        var projectReferences = AgentsComplianceAssemblyLoader.GetProjectReferenceAssemblyNames("Agents.Contracts");
        projectReferences.Should().BeEquivalentTo(["BuildingBlocks.Domain", "BuildingBlocks.Application"],
            "Agents.Contracts deve referenciar somente BuildingBlocks.Domain e BuildingBlocks.Application.");
    }

    /// <summary>
    /// Roadmap Agents Subfase 1.1: WebApp e BackofficeApp não podem referenciar Agents.Infrastructure.
    /// </summary>
    [Fact]
    public void Frontends_MustNotReferenceAgentsInfrastructure()
    {
        foreach (var assemblyName in AgentsComplianceAssemblyLoader.RequiredAssemblyNames)
        {
            AgentsComplianceAssemblyLoader.Load(assemblyName);
        }

        foreach (var projectPath in new[]
                 {
                     AgentsComplianceAssemblyLoader.ResolveWebAppProjectPath(),
                     AgentsComplianceAssemblyLoader.ResolveBackofficeAppProjectPath(),
                 })
        {
            projectPath.Should().NotBeNull("WebApp.csproj e BackofficeApp.csproj devem ser localizados a partir da raiz da solution.");

            var doc = XDocument.Load(projectPath!);
            var projectReferences = doc.Descendants()
                .Where(e => e.Name.LocalName == "ProjectReference")
                .Select(e => e.Attribute("Include")?.Value ?? string.Empty)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .ToList();

            projectReferences.Should().NotContain(
                path => path.Contains("Agents.Infrastructure", StringComparison.OrdinalIgnoreCase),
                $"{projectPath} não pode referenciar Agents.Infrastructure.");
        }
    }

    /// <summary>
    /// Roadmap Agents Subfase 1.1: AddAgentsModule registra MediatR via AddMessaging (ValidationBehavior).
    /// </summary>
    [Fact]
    public void AddAgentsModule_RegistersMessagingPipeline()
    {
        var infrastructureAssembly = AgentsComplianceAssemblyLoader.Load("Agents.Infrastructure");
        var extensionType = infrastructureAssembly.GetExportedTypes()
            .FirstOrDefault(t => t is { IsClass: true, IsSealed: true, IsAbstract: true }
                                 && t.Name == "AgentsModuleServiceExtensions");
        extensionType.Should().NotBeNull("Agents.Infrastructure deve expor AgentsModuleServiceExtensions.");

        var method = extensionType!.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m => m.Name == "AddAgentsModule");
        method.Should().NotBeNull("AddAgentsModule deve existir.");

        var parameters = method!.GetParameters();
        parameters.Should().HaveCount(2);
        parameters[0].ParameterType.Should().Be(typeof(IServiceCollection));
        parameters[1].ParameterType.Should().Be(typeof(IConfiguration));
        method.ReturnType.Should().Be(typeof(IServiceCollection));

        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();
        method.Invoke(null, [services, configuration]);

        services.Should().Contain(sd =>
            sd.ServiceType.IsGenericType &&
            sd.ServiceType.GetGenericTypeDefinition() == typeof(ICommandPipelineBehavior<,>) &&
            sd.ImplementationType != null &&
            sd.ImplementationType.IsGenericType &&
            sd.ImplementationType.GetGenericTypeDefinition() == typeof(ValidationBehavior<,>));
        services.Should().Contain(sd => sd.ServiceType == typeof(ICommandBus));
        services.Should().NotContain(sd => sd.ServiceType.FullName == "MediatR.IMediator");
    }

    /// <summary>
    /// Roadmap SiteIntelligence Subfase 1.1: Domain permanece puro (somente BuildingBlocks.Domain).
    /// </summary>
    [Fact]
    public void SiteIntelligenceDomain_MustNotReferenceInfrastructureOrPresentation()
    {
        var assembly = SiteIntelligenceComplianceAssemblyLoader.Load("SiteIntelligence.Domain");
        var referencedAssemblies = assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(n => n is not null)
            .ToList();

        referencedAssemblies.Should().NotContain(name => name!.Contains("Infrastructure"),
            "SiteIntelligence.Domain não pode depender da camada de Infrastructure.");
        referencedAssemblies.Should().NotContain(name => name!.Contains("EntityFrameworkCore"),
            "SiteIntelligence.Domain não pode depender de persistência (EF Core).");
        referencedAssemblies.Should().NotContain(name => name!.Contains("AspNetCore"),
            "SiteIntelligence.Domain não pode depender de ASP.NET Core.");
        referencedAssemblies.Should().NotContain(name => name!.Contains("MassTransit"),
            "SiteIntelligence.Domain não pode depender de MassTransit.");
        referencedAssemblies.Should().NotContain(name => name!.Contains("RabbitMQ.Client"),
            "SiteIntelligence.Domain não pode depender de RabbitMQ.Client.");
        referencedAssemblies.Should().NotContain(name => name!.Contains("AWSSDK"),
            "SiteIntelligence.Domain não pode depender de AWSSDK.");

        var projectReferences = SiteIntelligenceComplianceAssemblyLoader.GetProjectReferenceAssemblyNames("SiteIntelligence.Domain");
        projectReferences.Should().BeEquivalentTo(["BuildingBlocks.Domain"],
            "SiteIntelligence.Domain deve referenciar apenas BuildingBlocks.Domain.");
    }

    /// <summary>
    /// Roadmap SiteIntelligence Subfase 1.1: Application isolada de Infrastructure, WebApi e outros módulos.
    /// </summary>
    [Fact]
    public void SiteIntelligenceApplication_MustNotReferenceForbiddenAssemblies()
    {
        var assembly = SiteIntelligenceComplianceAssemblyLoader.Load("SiteIntelligence.Application");
        var referencedAssemblies = assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(n => n is not null)
            .ToList();

        referencedAssemblies.Should().NotContain(name => name!.Contains("SiteIntelligence.Infrastructure"),
            "SiteIntelligence.Application não pode referenciar SiteIntelligence.Infrastructure.");
        referencedAssemblies.Should().NotContain(name => name!.Contains("WebApi"),
            "SiteIntelligence.Application não pode referenciar WebApi.");
        referencedAssemblies.Should().NotContain(name => name!.StartsWith("Agents.", StringComparison.Ordinal),
            "SiteIntelligence.Application não pode referenciar Agents.*.");
        referencedAssemblies.Should().NotContain(name => name!.StartsWith("SocialPublishing.", StringComparison.Ordinal),
            "SiteIntelligence.Application não pode referenciar SocialPublishing.*.");
        referencedAssemblies.Should().NotContain(name => name!.StartsWith("Integrations.", StringComparison.Ordinal),
            "SiteIntelligence.Application não pode referenciar Integrations.*.");
        referencedAssemblies.Should().NotContain(name => name!.StartsWith("Analytics.", StringComparison.Ordinal),
            "SiteIntelligence.Application não pode referenciar Analytics.*.");
        referencedAssemblies.Should().NotContain(name => name!.StartsWith("Tenants.", StringComparison.Ordinal),
            "SiteIntelligence.Application não pode referenciar Tenants.*.");
        referencedAssemblies.Should().NotContain(name => name!.EndsWith(".Infrastructure", StringComparison.Ordinal),
            "SiteIntelligence.Application não pode referenciar *.Infrastructure.");

        var projectReferences = SiteIntelligenceComplianceAssemblyLoader.GetProjectReferenceAssemblyNames("SiteIntelligence.Application");
        projectReferences.Should().BeEquivalentTo(
            ["SiteIntelligence.Domain", "SiteIntelligence.Contracts", "BuildingBlocks.Application"],
            "SiteIntelligence.Application deve referenciar Domain, Contracts e BuildingBlocks.Application.");
    }

    /// <summary>
    /// Roadmap SiteIntelligence Subfase 1.1: Contracts expõe apenas tipos de integração leves sobre BuildingBlocks.
    /// </summary>
    [Fact]
    public void SiteIntelligenceContracts_MustReferenceOnlyBuildingBlocks()
    {
        SiteIntelligenceComplianceAssemblyLoader.Load("SiteIntelligence.Contracts");

        var projectReferences = SiteIntelligenceComplianceAssemblyLoader.GetProjectReferenceAssemblyNames("SiteIntelligence.Contracts");
        projectReferences.Should().BeEquivalentTo(["BuildingBlocks.Domain", "BuildingBlocks.Application"],
            "SiteIntelligence.Contracts deve referenciar somente BuildingBlocks.Domain e BuildingBlocks.Application.");
    }

    /// <summary>
    /// Roadmap SiteIntelligence Subfase 1.1: WebApp e BackofficeApp não podem referenciar SiteIntelligence.Infrastructure.
    /// </summary>
    [Fact]
    public void Frontends_MustNotReferenceSiteIntelligenceInfrastructure()
    {
        foreach (var assemblyName in SiteIntelligenceComplianceAssemblyLoader.RequiredAssemblyNames)
        {
            SiteIntelligenceComplianceAssemblyLoader.Load(assemblyName);
        }

        foreach (var projectPath in new[]
                 {
                     SiteIntelligenceComplianceAssemblyLoader.ResolveWebAppProjectPath(),
                     SiteIntelligenceComplianceAssemblyLoader.ResolveBackofficeAppProjectPath(),
                 })
        {
            projectPath.Should().NotBeNull("WebApp.csproj e BackofficeApp.csproj devem ser localizados a partir da raiz da solution.");

            var doc = XDocument.Load(projectPath!);
            var projectReferences = doc.Descendants()
                .Where(e => e.Name.LocalName == "ProjectReference")
                .Select(e => e.Attribute("Include")?.Value ?? string.Empty)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .ToList();

            projectReferences.Should().NotContain(
                path => path.Contains("SiteIntelligence.Infrastructure", StringComparison.OrdinalIgnoreCase),
                $"{projectPath} não pode referenciar SiteIntelligence.Infrastructure.");
        }
    }

    /// <summary>
    /// Roadmap SiteIntelligence Subfase 3.3: PeachPDF fica só em SiteIntelligence.Infrastructure.
    /// </summary>
    [Fact]
    public void SiteReportPdfRenderer_MustStayInSiteIntelligenceInfrastructure()
    {
        var solutionRoot = ObjectStorageSdkComplianceScanner.ResolveSolutionRoot();
        solutionRoot.Should().NotBeNull();

        var allowed = Path.Combine(
            solutionRoot!,
            "src",
            "Backend",
            "Modules",
            "SiteIntelligence",
            "SiteIntelligence.Infrastructure",
            "SiteIntelligence.Infrastructure.csproj");

        foreach (var csprojPath in Directory.EnumerateFiles(solutionRoot!, "*.csproj", SearchOption.AllDirectories))
        {
            if (string.Equals(csprojPath, allowed, StringComparison.Ordinal))
            {
                continue;
            }

            var doc = XDocument.Load(csprojPath);
            var packageRefs = doc.Descendants()
                .Where(e => e.Name.LocalName == "PackageReference")
                .Select(e => e.Attribute("Include")?.Value ?? string.Empty)
                .Where(v => !string.IsNullOrWhiteSpace(v));

            packageRefs.Should().NotContain(
                package => package.StartsWith("PeachPDF", StringComparison.OrdinalIgnoreCase),
                $"{csprojPath} não pode referenciar PeachPDF.");
        }

        foreach (var assemblyName in new[]
                 {
                     "SiteIntelligence.Domain",
                     "SiteIntelligence.Application",
                     "SiteIntelligence.Contracts",
                 })
        {
            var assembly = SiteIntelligenceComplianceAssemblyLoader.Load(assemblyName);
            assembly.GetReferencedAssemblies()
                .Select(reference => reference.Name)
                .Should().NotContain(name => name != null && name.StartsWith("PeachPDF", StringComparison.OrdinalIgnoreCase),
                    $"{assemblyName} não pode referenciar PeachPDF.");
        }

        var infrastructure = SiteIntelligenceComplianceAssemblyLoader.Load("SiteIntelligence.Infrastructure");
        infrastructure.GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .Should().Contain(name => name != null && name.StartsWith("PeachPDF", StringComparison.OrdinalIgnoreCase),
                "SiteIntelligence.Infrastructure deve referenciar PeachPDF.");
    }

    /// <summary>
    /// Roadmap SiteIntelligence Subfase 1.1: AddSiteIntelligenceModule registra o pipeline in-process via AddMessaging (ValidationBehavior).
    /// </summary>
    [Fact]
    public void AddSiteIntelligenceModule_RegistersMessagingPipeline()
    {
        var infrastructureAssembly = SiteIntelligenceComplianceAssemblyLoader.Load("SiteIntelligence.Infrastructure");
        var extensionType = infrastructureAssembly.GetExportedTypes()
            .FirstOrDefault(t => t is { IsClass: true, IsSealed: true, IsAbstract: true }
                                 && t.Name == "SiteIntelligenceModuleServiceExtensions");
        extensionType.Should().NotBeNull("SiteIntelligence.Infrastructure deve expor SiteIntelligenceModuleServiceExtensions.");

        var method = extensionType!.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m => m.Name == "AddSiteIntelligenceModule");
        method.Should().NotBeNull("AddSiteIntelligenceModule deve existir.");

        var parameters = method!.GetParameters();
        parameters.Should().HaveCount(2);
        parameters[0].ParameterType.Should().Be(typeof(IServiceCollection));
        parameters[1].ParameterType.Should().Be(typeof(IConfiguration));
        method.ReturnType.Should().Be(typeof(IServiceCollection));

        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();
        method.Invoke(null, [services, configuration]);

        services.Should().Contain(sd =>
            sd.ServiceType.IsGenericType &&
            sd.ServiceType.GetGenericTypeDefinition() == typeof(ICommandPipelineBehavior<,>) &&
            sd.ImplementationType != null &&
            sd.ImplementationType.IsGenericType &&
            sd.ImplementationType.GetGenericTypeDefinition() == typeof(ValidationBehavior<,>));
        services.Should().Contain(sd => sd.ServiceType == typeof(ICommandBus));
        services.Should().NotContain(sd => sd.ServiceType.FullName == "MediatR.IMediator");
    }
}

/// <summary>
/// Carrega assemblies SocialPublishing por nome para testes de conformidade sem referência de projeto obrigatória na compilação inicial.
/// </summary>
internal static class SocialPublishingComplianceAssemblyLoader
{
    /// <summary>
    /// Nomes dos assemblies do bounded context SocialPublishing exigidos pelos testes de conformidade.
    /// </summary>
    public static readonly string[] RequiredAssemblyNames =
    [
        "SocialPublishing.Domain",
        "SocialPublishing.Contracts",
        "SocialPublishing.Application",
        "SocialPublishing.Infrastructure"
    ];

    /// <summary>
    /// Tenta carregar um assembly pelo nome simples; retorna null se ainda não foi compilado na solution.
    /// </summary>
    /// <param name="assemblyName">Nome simples do assembly (ex.: SocialPublishing.Domain).</param>
    /// <returns>Assembly carregado ou null.</returns>
    public static Assembly? TryLoad(string assemblyName)
    {
        try
        {
            return Assembly.Load(new AssemblyName(assemblyName));
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (FileLoadException)
        {
            return null;
        }
    }

    /// <summary>
    /// Carrega um assembly pelo nome simples ou falha o teste com mensagem explícita.
    /// </summary>
    /// <param name="assemblyName">Nome simples do assembly.</param>
    /// <returns>Assembly carregado.</returns>
    public static Assembly Load(string assemblyName)
    {
        var assembly = TryLoad(assemblyName);
        assembly.Should().NotBeNull($"O assembly {assemblyName} deve existir e ser carregável.");
        return assembly!;
    }

    /// <summary>
    /// Localiza WebApp.csproj subindo a partir do diretório base do teste até encontrar AdMetricsPro.sln.
    /// </summary>
    /// <returns>Caminho absoluto para WebApp.csproj ou null se a solution não for encontrada.</returns>
    public static string? ResolveWebAppProjectPath()
    {
        return ResolveProjectPath("src", "Frontend", "WebApp", "WebApp.csproj");
    }

    /// <summary>
    /// Lê os nomes de assembly inferidos das entradas ProjectReference de um projeto SocialPublishing.
    /// </summary>
    /// <param name="projectAssemblyName">Nome do projeto (ex.: SocialPublishing.Domain).</param>
    /// <returns>Nomes simples dos assemblies referenciados via ProjectReference.</returns>
    public static IReadOnlyList<string> GetProjectReferenceAssemblyNames(string projectAssemblyName)
    {
        var csprojPath = ResolveProjectPath(
            "src",
            "Backend",
            "Modules",
            "SocialPublishing",
            projectAssemblyName,
            $"{projectAssemblyName}.csproj");
        csprojPath.Should().NotBeNull($"{projectAssemblyName}.csproj deve existir na solution.");

        var doc = XDocument.Load(csprojPath!);
        return doc.Descendants()
            .Where(e => e.Name.LocalName == "ProjectReference")
            .Select(e => e.Attribute("Include")?.Value ?? string.Empty)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(path => Path.GetFileNameWithoutExtension(path.Replace('\\', '/')))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
    }

    private static string? ResolveProjectPath(params string[] relativeSegments)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var slnPath = Path.Combine(directory.FullName, "AdMetricsPro.sln");
            if (File.Exists(slnPath))
            {
                var candidate = Path.Combine([directory.FullName, ..relativeSegments]);
                return File.Exists(candidate) ? candidate : null;
            }

            directory = directory.Parent;
        }

        return null;
    }
}

/// <summary>
/// Carrega assemblies Agents por nome para testes de conformidade sem referência de projeto obrigatória na compilação inicial.
/// </summary>
internal static class AgentsComplianceAssemblyLoader
{
    /// <summary>
    /// Nomes dos assemblies do bounded context Agents exigidos pelos testes de conformidade.
    /// </summary>
    public static readonly string[] RequiredAssemblyNames =
    [
        "Agents.Domain",
        "Agents.Contracts",
        "Agents.Application",
        "Agents.Infrastructure"
    ];

    /// <summary>
    /// Tenta carregar um assembly pelo nome simples; retorna null se ainda não foi compilado na solution.
    /// </summary>
    /// <param name="assemblyName">Nome simples do assembly (ex.: Agents.Domain).</param>
    /// <returns>Assembly carregado ou null.</returns>
    public static Assembly? TryLoad(string assemblyName)
    {
        try
        {
            return Assembly.Load(new AssemblyName(assemblyName));
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (FileLoadException)
        {
            return null;
        }
    }

    /// <summary>
    /// Carrega um assembly pelo nome simples ou falha o teste com mensagem explícita.
    /// </summary>
    /// <param name="assemblyName">Nome simples do assembly.</param>
    /// <returns>Assembly carregado.</returns>
    public static Assembly Load(string assemblyName)
    {
        var assembly = TryLoad(assemblyName);
        assembly.Should().NotBeNull($"O assembly {assemblyName} deve existir e ser carregável.");
        return assembly!;
    }

    /// <summary>
    /// Localiza WebApp.csproj subindo a partir do diretório base do teste até encontrar AdMetricsPro.sln.
    /// </summary>
    /// <returns>Caminho absoluto para WebApp.csproj ou null se a solution não for encontrada.</returns>
    public static string? ResolveWebAppProjectPath()
    {
        return ResolveProjectPath("src", "Frontend", "WebApp", "WebApp.csproj");
    }

    /// <summary>
    /// Localiza BackofficeApp.csproj subindo a partir do diretório base do teste até encontrar AdMetricsPro.sln.
    /// </summary>
    /// <returns>Caminho absoluto para BackofficeApp.csproj ou null se a solution não for encontrada.</returns>
    public static string? ResolveBackofficeAppProjectPath()
    {
        return ResolveProjectPath("src", "Frontend", "BackofficeApp", "BackofficeApp.csproj");
    }

    /// <summary>
    /// Lê os nomes de assembly inferidos das entradas ProjectReference de um projeto Agents.
    /// </summary>
    /// <param name="projectAssemblyName">Nome do projeto (ex.: Agents.Domain).</param>
    /// <returns>Nomes simples dos assemblies referenciados via ProjectReference.</returns>
    public static IReadOnlyList<string> GetProjectReferenceAssemblyNames(string projectAssemblyName)
    {
        var csprojPath = ResolveProjectPath(
            "src",
            "Backend",
            "Modules",
            "Agents",
            projectAssemblyName,
            $"{projectAssemblyName}.csproj");
        csprojPath.Should().NotBeNull($"{projectAssemblyName}.csproj deve existir na solution.");

        var doc = XDocument.Load(csprojPath!);
        return doc.Descendants()
            .Where(e => e.Name.LocalName == "ProjectReference")
            .Select(e => e.Attribute("Include")?.Value ?? string.Empty)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(path => Path.GetFileNameWithoutExtension(path.Replace('\\', '/')))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
    }

    private static string? ResolveProjectPath(params string[] relativeSegments)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var slnPath = Path.Combine(directory.FullName, "AdMetricsPro.sln");
            if (File.Exists(slnPath))
            {
                var candidate = Path.Combine([directory.FullName, ..relativeSegments]);
                return File.Exists(candidate) ? candidate : null;
            }

            directory = directory.Parent;
        }

        return null;
    }
}

/// <summary>
/// Carrega assemblies SiteIntelligence por nome para testes de conformidade sem referência de projeto obrigatória na compilação inicial.
/// </summary>
internal static class SiteIntelligenceComplianceAssemblyLoader
{
    /// <summary>
    /// Nomes dos assemblies do bounded context SiteIntelligence exigidos pelos testes de conformidade.
    /// </summary>
    public static readonly string[] RequiredAssemblyNames =
    [
        "SiteIntelligence.Domain",
        "SiteIntelligence.Contracts",
        "SiteIntelligence.Application",
        "SiteIntelligence.Infrastructure"
    ];

    /// <summary>
    /// Tenta carregar um assembly pelo nome simples; retorna null se ainda não foi compilado na solution.
    /// </summary>
    /// <param name="assemblyName">Nome simples do assembly (ex.: SiteIntelligence.Domain).</param>
    /// <returns>Assembly carregado ou null.</returns>
    public static Assembly? TryLoad(string assemblyName)
    {
        try
        {
            return Assembly.Load(new AssemblyName(assemblyName));
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (FileLoadException)
        {
            return null;
        }
    }

    /// <summary>
    /// Carrega um assembly pelo nome simples ou falha o teste com mensagem explícita.
    /// </summary>
    /// <param name="assemblyName">Nome simples do assembly.</param>
    /// <returns>Assembly carregado.</returns>
    public static Assembly Load(string assemblyName)
    {
        var assembly = TryLoad(assemblyName);
        assembly.Should().NotBeNull($"O assembly {assemblyName} deve existir e ser carregável.");
        return assembly!;
    }

    /// <summary>
    /// Localiza WebApp.csproj subindo a partir do diretório base do teste até encontrar AdMetricsPro.sln.
    /// </summary>
    /// <returns>Caminho absoluto para WebApp.csproj ou null se a solution não for encontrada.</returns>
    public static string? ResolveWebAppProjectPath()
    {
        return ResolveProjectPath("src", "Frontend", "WebApp", "WebApp.csproj");
    }

    /// <summary>
    /// Localiza BackofficeApp.csproj subindo a partir do diretório base do teste até encontrar AdMetricsPro.sln.
    /// </summary>
    /// <returns>Caminho absoluto para BackofficeApp.csproj ou null se a solution não for encontrada.</returns>
    public static string? ResolveBackofficeAppProjectPath()
    {
        return ResolveProjectPath("src", "Frontend", "BackofficeApp", "BackofficeApp.csproj");
    }

    /// <summary>
    /// Lê os nomes de assembly inferidos das entradas ProjectReference de um projeto SiteIntelligence.
    /// </summary>
    /// <param name="projectAssemblyName">Nome do projeto (ex.: SiteIntelligence.Domain).</param>
    /// <returns>Nomes simples dos assemblies referenciados via ProjectReference.</returns>
    public static IReadOnlyList<string> GetProjectReferenceAssemblyNames(string projectAssemblyName)
    {
        var csprojPath = ResolveProjectPath(
            "src",
            "Backend",
            "Modules",
            "SiteIntelligence",
            projectAssemblyName,
            $"{projectAssemblyName}.csproj");
        csprojPath.Should().NotBeNull($"{projectAssemblyName}.csproj deve existir na solution.");

        var doc = XDocument.Load(csprojPath!);
        return doc.Descendants()
            .Where(e => e.Name.LocalName == "ProjectReference")
            .Select(e => e.Attribute("Include")?.Value ?? string.Empty)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(path => Path.GetFileNameWithoutExtension(path.Replace('\\', '/')))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
    }

    private static string? ResolveProjectPath(params string[] relativeSegments)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var slnPath = Path.Combine(directory.FullName, "AdMetricsPro.sln");
            if (File.Exists(slnPath))
            {
                var candidate = Path.Combine([directory.FullName, ..relativeSegments]);
                return File.Exists(candidate) ? candidate : null;
            }

            directory = directory.Parent;
        }

        return null;
    }
}

/// <summary>
/// Localiza projetos que não podem referenciar AWSSDK fora de BuildingBlocks.Infrastructure (ADR 0053 Fase 2).
/// </summary>
internal static class ObjectStorageSdkComplianceScanner
{
    /// <summary>
    /// Raiz da solution AdMetricsPro.
    /// </summary>
    /// <returns>Caminho da pasta que contém AdMetricsPro.sln ou null.</returns>
    public static string? ResolveSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var slnPath = Path.Combine(directory.FullName, "AdMetricsPro.sln");
            if (File.Exists(slnPath))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }

    /// <summary>
    /// Enumera Domain, Application, frontends e SocialPublishing.Infrastructure.
    /// </summary>
    /// <returns>Caminhos absolutos de .csproj sob guarda.</returns>
    public static IEnumerable<string> EnumerateGuardedProjectPaths()
    {
        var solutionRoot = ResolveSolutionRoot();
        solutionRoot.Should().NotBeNull("AdMetricsPro.sln deve ser encontrado.");

        var backendSrc = Path.Combine(solutionRoot!, "src", "Backend");
        var frontendSrc = Path.Combine(solutionRoot!, "src", "Frontend");

        var paths = new List<string>();
        if (Directory.Exists(backendSrc))
        {
            paths.AddRange(Directory.EnumerateFiles(backendSrc, "*.Domain.csproj", SearchOption.AllDirectories));
            paths.AddRange(Directory.EnumerateFiles(backendSrc, "*.Application.csproj", SearchOption.AllDirectories));
            var socialInfra = Path.Combine(
                backendSrc,
                "Modules",
                "SocialPublishing",
                "SocialPublishing.Infrastructure",
                "SocialPublishing.Infrastructure.csproj");
            if (File.Exists(socialInfra))
            {
                paths.Add(socialInfra);
            }

            var agentsInfra = Path.Combine(
                backendSrc,
                "Modules",
                "Agents",
                "Agents.Infrastructure",
                "Agents.Infrastructure.csproj");
            if (File.Exists(agentsInfra))
            {
                paths.Add(agentsInfra);
            }

            var siteIntelligenceInfra = Path.Combine(
                backendSrc,
                "Modules",
                "SiteIntelligence",
                "SiteIntelligence.Infrastructure",
                "SiteIntelligence.Infrastructure.csproj");
            if (File.Exists(siteIntelligenceInfra))
            {
                paths.Add(siteIntelligenceInfra);
            }
        }

        var webApp = Path.Combine(frontendSrc, "WebApp", "WebApp.csproj");
        if (File.Exists(webApp))
        {
            paths.Add(webApp);
        }

        var backoffice = Path.Combine(frontendSrc, "BackofficeApp", "BackofficeApp.csproj");
        if (File.Exists(backoffice))
        {
            paths.Add(backoffice);
        }

        return paths.OrderBy(p => p, StringComparer.Ordinal);
    }
}

/// <summary>
/// Localiza projetos que não podem referenciar o transporte RabbitMQ na Fase 2 do ADR 0052.
/// </summary>
internal static class MessagingBrokerComplianceScanner
{
    /// <summary>
    /// Enumera caminhos absolutos de .csproj de Domain, Application, WebApp e BackofficeApp.
    /// </summary>
    /// <returns>Caminhos de projetos sob guarda arquitetural.</returns>
    public static IEnumerable<string> EnumerateGuardedProjectPaths()
    {
        var solutionRoot = ResolveSolutionRoot();
        solutionRoot.Should().NotBeNull("AdMetricsPro.sln deve ser encontrado.");

        var backendSrc = Path.Combine(solutionRoot!, "src", "Backend");
        var frontendSrc = Path.Combine(solutionRoot!, "src", "Frontend");

        var paths = new List<string>();
        if (Directory.Exists(backendSrc))
        {
            paths.AddRange(Directory.EnumerateFiles(backendSrc, "*.Domain.csproj", SearchOption.AllDirectories));
            paths.AddRange(Directory.EnumerateFiles(backendSrc, "*.Application.csproj", SearchOption.AllDirectories));
        }

        var webApp = Path.Combine(frontendSrc, "WebApp", "WebApp.csproj");
        if (File.Exists(webApp))
        {
            paths.Add(webApp);
        }

        var backoffice = Path.Combine(frontendSrc, "BackofficeApp", "BackofficeApp.csproj");
        if (File.Exists(backoffice))
        {
            paths.Add(backoffice);
        }

        return paths.OrderBy(p => p, StringComparer.Ordinal);
    }

    /// <summary>
    /// Expõe a raiz da solution para testes de conformidade de pacotes.
    /// </summary>
    /// <returns>Caminho absoluto da pasta que contém AdMetricsPro.sln, ou nulo.</returns>
    public static string? ResolveSolutionRootForTests() => ResolveSolutionRoot();

    private static string? ResolveSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var slnPath = Path.Combine(directory.FullName, "AdMetricsPro.sln");
            if (File.Exists(slnPath))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }
}
