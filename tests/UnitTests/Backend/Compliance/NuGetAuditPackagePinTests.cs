using System.Xml.Linq;
using FluentAssertions;

namespace UnitTests.Backend.Compliance;

/// <summary>
/// Impede regressão dos pins que eliminam NU1902 e NU1903 no restore de dezembro de 2026.
/// </summary>
public sealed class NuGetAuditPackagePinTests
{
    /// <summary>
    /// Exige <c>Microsoft.Bcl.Cryptography</c> 10.0.16 para cobrir GHSA-jhxf-6qff-p2jg,
    /// trazido em 10.0.2 por <c>Microsoft.IdentityModel.Tokens</c>.
    /// </summary>
    [Fact]
    public void BuildingBlocksInfrastructure_PinsBclCryptographyAtPatchedVersion()
    {
        var version = ReadPackageVersion(
            [
                "src",
                "Backend",
                "BuildingBlocks",
                "BuildingBlocks.Infrastructure",
                "BuildingBlocks.Infrastructure.csproj",
            ],
            "Microsoft.Bcl.Cryptography");

        Version.Parse(version).Should().BeGreaterThanOrEqualTo(new Version(10, 0, 16));
    }

    /// <summary>
    /// Exige Identity 10.0.16 para cobrir GHSA-47j5-f64q-w7xc e GHSA-fq9x-gv3c-8fxr.
    /// </summary>
    [Fact]
    public void MasterInfrastructure_PinsIdentityPackagesAtPatchedVersion()
    {
        var identity = ReadPackageVersion(
            [
                "src",
                "Backend",
                "Modules",
                "Master",
                "Master.Infrastructure",
                "Master.Infrastructure.csproj",
            ],
            "Microsoft.AspNetCore.Identity.EntityFrameworkCore");

        Version.Parse(identity).Should().BeGreaterThanOrEqualTo(new Version(10, 0, 16));
    }

    /// <summary>
    /// Exige <c>Microsoft.Extensions.Validation</c> 10.0.16 para cobrir GHSA-rqwp-67g9-2w53,
    /// trazido em 10.0.10 pelo bUnit.
    /// </summary>
    [Fact]
    public void FrontendUnitTests_PinsExtensionsValidationAtPatchedVersion()
    {
        var version = ReadPackageVersion(
            ["tests", "UnitTests", "Frontend", "UnitTests.Frontend.csproj"],
            "Microsoft.Extensions.Validation");

        Version.Parse(version).Should().BeGreaterThanOrEqualTo(new Version(10, 0, 16));
    }

    /// <summary>Lê o atributo Version de um PackageReference a partir da raiz da solution.</summary>
    /// <param name="relativeParts">Segmentos do caminho do csproj, relativos à solution.</param>
    /// <param name="packageId">Identificador NuGet do pacote.</param>
    /// <returns>Versão declarada no csproj.</returns>
    private static string ReadPackageVersion(string[] relativeParts, string packageId)
    {
        var solutionRoot = FindSolutionRoot();
        var csprojPath = relativeParts.Aggregate(solutionRoot, Path.Combine);
        var document = XDocument.Load(csprojPath);
        var version = document
            .Descendants()
            .First(element =>
                element.Name.LocalName == "PackageReference"
                && string.Equals(
                    (string?)element.Attribute("Include"),
                    packageId,
                    StringComparison.Ordinal))
            .Attribute("Version")
            ?.Value;

        version.Should().NotBeNullOrWhiteSpace($"{packageId} deve estar pinado em {csprojPath}.");
        return version!;
    }

    /// <summary>Sobe a partir do diretório de saída do teste até a pasta que contém a solution.</summary>
    /// <returns>Caminho absoluto da raiz do repositório.</returns>
    private static string FindSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AdMetricsPro.sln")))
        {
            directory = directory.Parent;
        }

        directory.Should().NotBeNull("AdMetricsPro.sln deve ser localizada a partir do diretório do teste.");
        return directory!.FullName;
    }
}
