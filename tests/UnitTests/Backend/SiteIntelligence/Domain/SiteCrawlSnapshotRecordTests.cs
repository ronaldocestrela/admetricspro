using FluentAssertions;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Domain;

/// <summary>
/// Testes da fábrica dos metadados do snapshot de crawl (Subfase 4.2).
/// </summary>
public sealed class SiteCrawlSnapshotRecordTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid RunId = Guid.Parse("3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910");

    /// <summary>
    /// Metadados válidos nascem com chave, semente e instante UTC.
    /// </summary>
    [Fact]
    public void Create_QuandoContratoValido_DeveAceitar()
    {
        var captured = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);
        var result = SiteCrawlSnapshotRecord.Create(
            WorkspaceId,
            "https://cliente.example/",
            captured,
            pagesCrawled: 2,
            "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb/crawl/cccccccccccccccccccccccccccccccc.json",
            SiteReportKind.Seo,
            RunId);

        result.IsSuccess.Should().BeTrue();
        result.Value.WorkspaceId.Should().Be(WorkspaceId);
        result.Value.SeedUrl.Should().Be("https://cliente.example/");
        result.Value.CapturedAtUtc.Should().Be(captured);
        result.Value.PagesCrawled.Should().Be(2);
        result.Value.SourceKind.Should().Be(SiteReportKind.Seo);
        result.Value.SourceRunId.Should().Be(RunId);
    }

    /// <summary>
    /// Workspace vazio falha com Site.WorkspaceRequired.
    /// </summary>
    [Fact]
    public void Create_QuandoWorkspaceVazio_DeveRetornarWorkspaceRequired()
    {
        var result = SiteCrawlSnapshotRecord.Create(
            Guid.Empty,
            "https://cliente.example/",
            DateTime.UtcNow,
            1,
            "key",
            SiteReportKind.Seo,
            RunId);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.WorkspaceRequired.Code);
    }

    /// <summary>
    /// Semente vazia, páginas abaixo de 1 ou chave vazia falham com Site.ReportInvalid.
    /// </summary>
    [Theory]
    [InlineData("", 1, "key")]
    [InlineData("https://cliente.example/", 0, "key")]
    [InlineData("https://cliente.example/", 1, "")]
    public void Create_QuandoContratoInvalido_DeveRetornarReportInvalid(string seedUrl, int pagesCrawled, string objectKey)
    {
        var result = SiteCrawlSnapshotRecord.Create(
            WorkspaceId,
            seedUrl,
            DateTime.UtcNow,
            pagesCrawled,
            objectKey,
            SiteReportKind.Geo,
            RunId);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
    }
}
