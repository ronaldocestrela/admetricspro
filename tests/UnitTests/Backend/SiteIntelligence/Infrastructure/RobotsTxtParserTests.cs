using FluentAssertions;
using SiteIntelligence.Infrastructure.Crawl;

namespace UnitTests.Backend.SiteIntelligence.Infrastructure;

/// <summary>
/// Testes do parser puro de robots.txt usado pelo coletor.
/// </summary>
public sealed class RobotsTxtParserTests
{
    private const string UserAgent = "AdMetricsProSiteAudit";

    /// <summary>
    /// Sem arquivo, qualquer caminho permanece permitido.
    /// </summary>
    [Fact]
    public void IsAllowed_QuandoRobotsAusente_DevePermitir()
    {
        RobotsTxtParser.IsAllowed(null, UserAgent, "/oferta").Should().BeTrue();
        RobotsTxtParser.IsAllowed("   ", UserAgent, "/").Should().BeTrue();
    }

    /// <summary>
    /// Disallow no grupo do user-agent do coletor bloqueia o caminho.
    /// </summary>
    [Fact]
    public void IsAllowed_QuandoDisallowNoGrupoDoColetor_DeveBloquear()
    {
        const string robots = """
            User-agent: AdMetricsProSiteAudit
            Disallow: /secreto
            """;

        RobotsTxtParser.IsAllowed(robots, UserAgent, "/secreto").Should().BeFalse();
        RobotsTxtParser.IsAllowed(robots, UserAgent, "/oferta").Should().BeTrue();
    }

    /// <summary>
    /// Sem grupo próprio, o coletor obedece o grupo asterisco.
    /// </summary>
    [Fact]
    public void IsAllowed_QuandoSoGrupoAsterisco_DeveUsarAsterisco()
    {
        const string robots = """
            User-agent: *
            Disallow: /privado
            """;

        RobotsTxtParser.IsAllowed(robots, UserAgent, "/privado").Should().BeFalse();
        RobotsTxtParser.IsAllowed(robots, UserAgent, "/publico").Should().BeTrue();
    }

    /// <summary>
    /// Grupo próprio prevalece sobre o asterisco.
    /// </summary>
    [Fact]
    public void IsAllowed_QuandoGrupoProprioExiste_DeveIgnorarAsterisco()
    {
        const string robots = """
            User-agent: *
            Disallow: /

            User-agent: AdMetricsProSiteAudit
            Disallow: /somente-este
            """;

        RobotsTxtParser.IsAllowed(robots, UserAgent, "/oferta").Should().BeTrue();
        RobotsTxtParser.IsAllowed(robots, UserAgent, "/somente-este").Should().BeFalse();
    }

    /// <summary>
    /// Disallow vazio libera o caminho.
    /// </summary>
    [Fact]
    public void IsAllowed_QuandoDisallowVazio_DevePermitir()
    {
        const string robots = """
            User-agent: *
            Disallow:
            """;

        RobotsTxtParser.IsAllowed(robots, UserAgent, "/qualquer").Should().BeTrue();
    }
}
