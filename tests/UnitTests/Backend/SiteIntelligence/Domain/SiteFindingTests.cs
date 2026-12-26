using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Domain;

/// <summary>
/// Testes unitários da fábrica de <see cref="SiteFinding"/>.
/// </summary>
public sealed class SiteFindingTests
{
    private const string Code = "Seo.TitleMissing";
    private const string Evidence = "A home não declara a tag title.";
    private const string Recommendation = "Incluir um title único com até 60 caracteres.";
    private const string Url = "https://cliente.example/";

    /// <summary>
    /// Valida que um achado válido grava código, severidade, URL, evidência e recomendação.
    /// </summary>
    [Theory]
    [InlineData(SiteFindingSeverity.Critical)]
    [InlineData(SiteFindingSeverity.High)]
    [InlineData(SiteFindingSeverity.Medium)]
    [InlineData(SiteFindingSeverity.Low)]
    [InlineData(SiteFindingSeverity.Info)]
    public void Create_ComDadosValidos_DeveGravarCampos(SiteFindingSeverity severity)
    {
        var result = SiteFinding.Create($"  {Code}  ", severity, $"  {Url}  ", $"  {Evidence}  ", $"  {Recommendation}  ");

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().NotBe(Guid.Empty);
        result.Value.Code.Should().Be(Code);
        result.Value.Severity.Should().Be(severity);
        result.Value.Url.Should().Be(Url);
        result.Value.Evidence.Should().Be(Evidence);
        result.Value.Recommendation.Should().Be(Recommendation);
    }

    /// <summary>
    /// Valida que URL nula ou em branco permanece nula.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_ComUrlAusente_DeveManterUrlNula(string? url)
    {
        var result = SiteFinding.Create(Code, SiteFindingSeverity.High, url, Evidence, Recommendation);

        result.IsSuccess.Should().BeTrue();
        result.Value.Url.Should().BeNull();
    }

    /// <summary>
    /// Valida que código vazio ou só espaço falha na fábrica.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_ComCodigoVazio_DeveRetornarFindingInvalid(string? code)
    {
        var result = SiteFinding.Create(code!, SiteFindingSeverity.High, Url, Evidence, Recommendation);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.FindingInvalid.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Valida que código acima do teto falha na fábrica.
    /// </summary>
    [Fact]
    public void Create_ComCodigoAcimaDoTeto_DeveRetornarFindingInvalid()
    {
        var result = SiteFinding.Create(
            new string('A', SiteIntelligenceLimits.MaxFindingCodeLength + 1),
            SiteFindingSeverity.High,
            Url,
            Evidence,
            Recommendation);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.FindingInvalid.Code);
    }

    /// <summary>
    /// Valida que severidade fora do enum falha na fábrica.
    /// </summary>
    [Fact]
    public void Create_ComSeveridadeDesconhecida_DeveRetornarFindingInvalid()
    {
        var result = SiteFinding.Create(Code, (SiteFindingSeverity)99, Url, Evidence, Recommendation);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.FindingInvalid.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Valida que evidência vazia ou acima do teto falha na fábrica.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_ComEvidenciaVazia_DeveRetornarFindingInvalid(string? evidence)
    {
        var result = SiteFinding.Create(Code, SiteFindingSeverity.Medium, Url, evidence!, Recommendation);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.FindingInvalid.Code);
    }

    /// <summary>
    /// Valida que evidência acima do teto falha na fábrica.
    /// </summary>
    [Fact]
    public void Create_ComEvidenciaAcimaDoTeto_DeveRetornarFindingInvalid()
    {
        var result = SiteFinding.Create(
            Code,
            SiteFindingSeverity.Medium,
            Url,
            new string('E', SiteIntelligenceLimits.MaxEvidenceLength + 1),
            Recommendation);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.FindingInvalid.Code);
    }

    /// <summary>
    /// Valida que recomendação vazia falha na fábrica.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_ComRecomendacaoVazia_DeveRetornarFindingInvalid(string? recommendation)
    {
        var result = SiteFinding.Create(Code, SiteFindingSeverity.Low, Url, Evidence, recommendation!);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.FindingInvalid.Code);
    }

    /// <summary>
    /// Valida que recomendação acima do teto falha na fábrica.
    /// </summary>
    [Fact]
    public void Create_ComRecomendacaoAcimaDoTeto_DeveRetornarFindingInvalid()
    {
        var result = SiteFinding.Create(
            Code,
            SiteFindingSeverity.Low,
            Url,
            Evidence,
            new string('R', SiteIntelligenceLimits.MaxRecommendationLength + 1));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.FindingInvalid.Code);
    }

    /// <summary>
    /// Valida que URL acima do teto falha na fábrica.
    /// </summary>
    [Fact]
    public void Create_ComUrlAcimaDoTeto_DeveRetornarFindingInvalid()
    {
        var result = SiteFinding.Create(
            Code,
            SiteFindingSeverity.Info,
            "https://cliente.example/" + new string('a', SiteIntelligenceLimits.MaxUrlLength),
            Evidence,
            Recommendation);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.FindingInvalid.Code);
    }
}
