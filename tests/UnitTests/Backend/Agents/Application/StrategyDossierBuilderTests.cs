using Agents.Application.Strategy;
using Agents.Domain;
using Agents.Domain.Dossiers;
using FluentAssertions;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes do builder do pacote de entrada do estrategista (roadmap 01, subfase 5.1).
/// O builder recebe DTOs e não consulta repositório.
/// </summary>
public sealed class StrategyDossierBuilderTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly DateTime WindowEnd = new(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Sem dossiê o builder devolve Agents.DossierNotFound.
    /// </summary>
    [Fact]
    public void Build_WhenDossierMissing_ShouldReturnDossierNotFound()
    {
        var result = StrategyDossierBuilder.Build(Sources(includeDossier: false));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierNotFound.Code);
    }

    /// <summary>
    /// Oferta ou ICP vazios devolvem Strategy.MissingOffer.
    /// </summary>
    [Theory]
    [InlineData("", "Agências")]
    [InlineData("Consultoria", "")]
    [InlineData("  ", "Agências")]
    public void Build_WhenOfferOrIcpMissing_ShouldReturnMissingOffer(string offer, string icp)
    {
        var result = StrategyDossierBuilder.Build(Sources(dossier: Dossier(offer, icp)));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(StrategyErrors.MissingOffer.Code);
    }

    /// <summary>
    /// Sem Brand Voice o pacote segue com lacuna brandVoice e BrandVoice nulo.
    /// </summary>
    [Fact]
    public void Build_WhenBrandVoiceMissing_ShouldRecordGapAndContinue()
    {
        var result = StrategyDossierBuilder.Build(Sources(includeBrandVoice: false));

        result.IsSuccess.Should().BeTrue();
        result.Value.BrandVoice.Should().BeNull();
        result.Value.Gaps.Should().Contain(StrategyGapCodes.BrandVoice);
        result.Value.Dossier.Should().NotBeNull();
    }

    /// <summary>
    /// Relatório SEO aprovado entra com approved true e sem lacuna de aprovação.
    /// </summary>
    [Fact]
    public void Build_WhenSeoApproved_ShouldMarkApproved()
    {
        var seo = Report("Seo", approved: true);
        var result = StrategyDossierBuilder.Build(Sources(seo: seo, geo: Report("Geo", approved: true)));

        result.IsSuccess.Should().BeTrue();
        result.Value.Seo.Should().NotBeNull();
        result.Value.Seo!.Approved.Should().BeTrue();
        result.Value.Gaps.Should().NotContain(StrategyGapCodes.SeoUnapproved);
        result.Value.Gaps.Should().NotContain(StrategyGapCodes.SeoReport);
    }

    /// <summary>
    /// Relatório SEO gerado e ainda não aprovado entra com approved false e lacuna seoUnapproved.
    /// </summary>
    [Fact]
    public void Build_WhenSeoUnapproved_ShouldMarkGap()
    {
        var result = StrategyDossierBuilder.Build(Sources(seo: Report("Seo", approved: false)));

        result.IsSuccess.Should().BeTrue();
        result.Value.Seo!.Approved.Should().BeFalse();
        result.Value.Gaps.Should().Contain(StrategyGapCodes.SeoUnapproved);
    }

    /// <summary>
    /// Sem relatório SEO o recorte fica nulo e a lacuna é seoReport.
    /// </summary>
    [Fact]
    public void Build_WhenSeoMissing_ShouldRecordSeoReportGap()
    {
        var result = StrategyDossierBuilder.Build(Sources(includeSeo: false, includeGeo: false));

        result.IsSuccess.Should().BeTrue();
        result.Value.Seo.Should().BeNull();
        result.Value.Geo.Should().BeNull();
        result.Value.Gaps.Should().Contain(StrategyGapCodes.SeoReport);
        result.Value.Gaps.Should().Contain(StrategyGapCodes.GeoReport);
    }

    /// <summary>
    /// Sem conta paga as métricas ficam nulas e a lacuna é paidMetrics. Lista vazia de campanhas permanece vazia.
    /// </summary>
    [Fact]
    public void Build_WhenNoPaidAccount_ShouldLeavePaidMetricsNull()
    {
        var result = StrategyDossierBuilder.Build(Sources(includePaidMetrics: false, hasPaidAccount: false));

        result.IsSuccess.Should().BeTrue();
        result.Value.PaidMetrics.Should().BeNull();
        result.Value.Gaps.Should().Contain(StrategyGapCodes.PaidMetrics);
    }

    /// <summary>
    /// Conta paga sem campanha conserva campaigns vazio, sem inventar zero de gasto.
    /// </summary>
    [Fact]
    public void Build_WhenPaidAccountHasNoCampaigns_ShouldKeepEmptyList()
    {
        var paid = new StrategyPaidMetricsSlice([], Spend: null, Clicks: null, Conversions: null, Cpa: null);
        var result = StrategyDossierBuilder.Build(Sources(paidMetrics: paid, hasPaidAccount: true));

        result.IsSuccess.Should().BeTrue();
        result.Value.PaidMetrics.Should().NotBeNull();
        result.Value.PaidMetrics!.Campaigns.Should().BeEmpty();
        result.Value.PaidMetrics.Spend.Should().BeNull();
        result.Value.Gaps.Should().NotContain(StrategyGapCodes.PaidMetrics);
    }

    /// <summary>
    /// Sem métrica social o recorte fica nulo e a lacuna é socialMetrics. A janela é de 28 dias UTC.
    /// </summary>
    [Fact]
    public void Build_WhenSocialMetricsMissing_ShouldRecordGapAndKeepWindow()
    {
        var result = StrategyDossierBuilder.Build(Sources(includeSocialMetrics: false));

        result.IsSuccess.Should().BeTrue();
        result.Value.SocialMetrics.Should().BeNull();
        result.Value.Gaps.Should().Contain(StrategyGapCodes.SocialMetrics);
        result.Value.WindowEndUtc.Should().Be(WindowEnd);
        result.Value.WindowStartUtc.Should().Be(WindowEnd.AddDays(-28));
        result.Value.Seo!.Findings.Should().OnlyContain(finding => finding.Evidence.Length < 500);
    }

    private static StrategyInputSources Sources(
        StrategyDossierSlice? dossier = null,
        StrategySiteReportSlice? seo = null,
        StrategySiteReportSlice? geo = null,
        StrategyPaidMetricsSlice? paidMetrics = null,
        bool hasPaidAccount = false,
        bool includeDossier = true,
        bool includeBrandVoice = true,
        bool includeSeo = true,
        bool includeGeo = true,
        bool includePaidMetrics = true,
        bool includeSocialMetrics = true)
    {
        if (includeDossier)
        {
            dossier ??= Dossier("Consultoria de tráfego pago", "Agências de médio porte no Brasil");
        }

        if (includeSeo)
        {
            seo ??= Report("Seo", approved: true);
        }

        if (includeGeo)
        {
            geo ??= Report("Geo", approved: true);
        }

        if (includePaidMetrics && paidMetrics is null && hasPaidAccount)
        {
            paidMetrics = new StrategyPaidMetricsSlice([], Spend: null, Clicks: null, Conversions: null, Cpa: null);
        }

        return new StrategyInputSources(
            WorkspaceId,
            includeDossier ? dossier : null,
            includeBrandVoice ? new StrategyBrandVoiceSlice(Guid.NewGuid(), "Direto", "Gestor", ["milagre"]) : null,
            includeSeo ? seo : null,
            includeGeo ? geo : null,
            new StrategyConnectionsSlice(hasPaidAccount, false, ["MetaAds"]),
            WindowEnd.AddDays(-28),
            WindowEnd,
            includePaidMetrics ? paidMetrics : null,
            includeSocialMetrics
                ? new StrategySocialMetricsSlice(["Instagram"], Followers: 1200, Engagement: 0.04m)
                : null,
            hasPaidAccount);
    }

    private static StrategyDossierSlice Dossier(string offer, string icp) =>
        new(
            Guid.NewGuid(),
            WorkspaceId,
            1,
            "https://cliente.example/oferta",
            offer,
            icp,
            5000m,
            [AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds],
            "Brasil",
            "São Paulo",
            ["garantido"],
            ["Concorrente A"],
            ["resultado em 7 dias"]);

    private static StrategySiteReportSlice Report(string kind, bool approved) =>
        new(
            Guid.NewGuid(),
            kind,
            approved,
            [
                new StrategyFindingSlice("Seo.TitleMissing", "High", "https://cliente.example/", "Title ausente.", "Incluir title."),
            ]);
}
