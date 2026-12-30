using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using NSubstitute;
using SiteIntelligence.Contracts.Reports;
using SiteIntelligence.Domain;
using Tenants.Application.Auth.DTOs;
using UnitTests.Frontend.Common;
using WebApp.Services.SiteIntelligence;
using WebApp.State;

namespace UnitTests.Frontend.Services;

/// <summary>
/// Testes do cliente HTTP <see cref="SiteReportsClient"/>.
/// A resposta sai de <see cref="TestHttpMessageHandler"/>. Nenhum teste instancia <c>DbContext</c>.
/// </summary>
public sealed class SiteReportsClientTests
{
    private readonly ITenantStateProvider _tenantStateProvider = Substitute.For<ITenantStateProvider>();
    private readonly ITenantSessionStateProvider _sessionStateProvider = Substitute.For<ITenantSessionStateProvider>();
    private readonly Guid _tenantId = Guid.NewGuid();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Configura tenant e sessão para os testes.
    /// </summary>
    public SiteReportsClientTests()
    {
        _tenantStateProvider.CurrentTenant.Returns(new TenantState(_tenantId, "Tenant", "tenant", null, TenantBranding.Default));
        _sessionStateProvider.CurrentSession.Returns(new AuthenticatedTenantUserDto(
            "token-seo",
            "Bearer",
            3600,
            Guid.NewGuid(),
            "ana@agencia.example",
            "Ana",
            "Owner",
            _tenantId,
            "agencia",
            null));
    }

    /// <summary>
    /// GET lista envia tenant, bearer e kind Seo, e lê o envelope <c>Result</c>.
    /// </summary>
    [Fact]
    public async Task ListSiteReportsAsync_ShouldSendTenantHeaderAndDeserializeResult()
    {
        var workspaceId = Guid.NewGuid();
        var report = SampleReport(workspaceId);

        string? capturedTenant = null;
        AuthenticationHeaderValue? authorization = null;
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/site-reports?workspaceId={workspaceId}&kind=Seo");
            request.Headers.TryGetValues("X-Tenant-Id", out var values).Should().BeTrue();
            capturedTenant = values!.First();
            authorization = request.Headers.Authorization;
            return Json(Result<IReadOnlyList<SiteReportDto>>.Success([report]));
        });

        var result = await CreateClient(handler).ListSiteReportsAsync(workspaceId, "Seo");

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].Id.Should().Be(report.Id);
        result.Value[0].Kind.Should().Be("Seo");
        result.Value[0].Findings.Should().ContainSingle(finding => finding.Code == "Seo.TitleMissing");
        capturedTenant.Should().Be(_tenantId.ToString());
        authorization.Should().NotBeNull();
        authorization!.Scheme.Should().Be("Bearer");
        authorization.Parameter.Should().Be("token-seo");
    }

    /// <summary>
    /// GET lista com kind Geo envia o query string e lê o achado de llms.txt.
    /// </summary>
    [Fact]
    public async Task ListSiteReportsAsync_WhenKindGeo_ShouldSendKindAndDeserializeLlmsTxtFinding()
    {
        var workspaceId = Guid.NewGuid();
        var report = SampleReport(workspaceId) with
        {
            Kind = "Geo",
            Summary = "O site ainda não publica llms.txt.",
            Actions = [new SiteReportActionDto("Geo.LlmsTxtMissing", "Low", "High")],
            Findings =
            [
                new SiteFindingDto(
                    Guid.Parse("1a2b3c4d-5e6f-4789-8abc-def012345678"),
                    "Geo.LlmsTxtMissing",
                    "Medium",
                    "https://cliente.example/",
                    "O arquivo llms.txt não foi encontrado na raiz do site.",
                    "Publicar llms.txt na raiz descrevendo a marca e a oferta."),
            ],
        };

        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/site-reports?workspaceId={workspaceId}&kind=Geo");
            return Json(Result<IReadOnlyList<SiteReportDto>>.Success([report]));
        });

        var result = await CreateClient(handler).ListSiteReportsAsync(workspaceId, "Geo");

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].Kind.Should().Be("Geo");
        result.Value[0].Findings.Should().ContainSingle(finding => finding.Code == "Geo.LlmsTxtMissing");
    }

    /// <summary>
    /// GET por id devolve achados, velocidade e avisos.
    /// </summary>
    [Fact]
    public async Task GetSiteReportAsync_ShouldDeserializeFindingsSpeedAndWarnings()
    {
        var workspaceId = Guid.NewGuid();
        var report = SampleReport(workspaceId) with
        {
            Summary = null,
            Warnings = ["Site.SummaryUnavailable"],
            Speed = new SiteReportSpeedDto("NotMeasured", "MissingApiKey", null, null, null),
        };

        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/site-reports/{report.Id}?workspaceId={workspaceId}");
            request.Headers.Authorization!.Parameter.Should().Be("token-seo");
            return Json(Result<SiteReportDto>.Success(report));
        });

        var result = await CreateClient(handler).GetSiteReportAsync(report.Id, workspaceId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Warnings.Should().Equal("Site.SummaryUnavailable");
        result.Value.Speed.Status.Should().Be("NotMeasured");
        result.Value.Speed.Reason.Should().Be("MissingApiKey");
        result.Value.Findings[0].Severity.Should().Be("High");
        result.Value.Findings[0].Evidence.Should().Be("A home não declara a tag title.");
    }

    /// <summary>
    /// GET do PDF com <c>application/pdf</c> devolve os bytes.
    /// </summary>
    [Fact]
    public async Task DownloadSiteReportPdfAsync_WhenPdf_ShouldReturnBytes()
    {
        var workspaceId = Guid.NewGuid();
        var reportId = Guid.NewGuid();
        var pdf = Encoding.ASCII.GetBytes("%PDF-1.4 site-report");

        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/site-reports/{reportId}/pdf?workspaceId={workspaceId}");
            request.Headers.TryGetValues("X-Tenant-Id", out var values).Should().BeTrue();
            values!.First().Should().Be(_tenantId.ToString());
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(pdf)
                {
                    Headers = { ContentType = new MediaTypeHeaderValue("application/pdf") },
                },
            };
        });

        var result = await CreateClient(handler).DownloadSiteReportPdfAsync(reportId, workspaceId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Equal(pdf);
    }

    /// <summary>
    /// Falha JSON do PDF preserva o código estável da API.
    /// </summary>
    [Theory]
    [InlineData("Site.ReportNotFound")]
    [InlineData("Storage.WriteFailed")]
    [InlineData("Site.PdfRenderFailed")]
    public async Task DownloadSiteReportPdfAsync_WhenJsonFailure_ShouldReturnApiErrorCode(string code)
    {
        var error = code switch
        {
            "Site.ReportNotFound" => SiteIntelligenceErrors.ReportNotFound,
            "Storage.WriteFailed" => StorageErrors.WriteFailed,
            _ => SiteIntelligenceErrors.PdfRenderFailed,
        };

        var handler = new TestHttpMessageHandler((_, _) => Json(Result.Failure(error), HttpStatusCode.BadRequest));

        var result = await CreateClient(handler).DownloadSiteReportPdfAsync(Guid.NewGuid(), Guid.NewGuid());

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(code);
    }

    /// <summary>
    /// Corpo JSON nulo vira falha de borda, sem lançar.
    /// </summary>
    [Fact]
    public async Task ListSiteReportsAsync_WhenBodyIsNull_ShouldReturnInvalidResponse()
    {
        var handler = new TestHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("null", Encoding.UTF8, "application/json"),
        });

        var result = await CreateClient(handler).ListSiteReportsAsync(Guid.NewGuid(), "Seo");

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Site.InvalidResponse");
    }

    /// <summary>
    /// Falha de transporte vira código de borda, sem lançar.
    /// </summary>
    [Fact]
    public async Task GetSiteReportAsync_WhenTransportFails_ShouldReturnNetworkError()
    {
        var handler = new TestHttpMessageHandler((_, _) => throw new HttpRequestException("offline"));

        var result = await CreateClient(handler).GetSiteReportAsync(Guid.NewGuid(), Guid.NewGuid());

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Site.NetworkError");
        result.Error.Description.Should().Contain("offline");
    }

    /// <summary>
    /// Workspace vazio não chama a API.
    /// </summary>
    [Fact]
    public async Task ListAndGet_WhenWorkspaceEmpty_ShouldReturnWorkspaceRequiredWithoutHttp()
    {
        var called = false;
        var handler = new TestHttpMessageHandler((_, _) =>
        {
            called = true;
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var client = CreateClient(handler);

        var list = await client.ListSiteReportsAsync(Guid.Empty, "Seo");
        var get = await client.GetSiteReportAsync(Guid.NewGuid(), Guid.Empty);
        var pdf = await client.DownloadSiteReportPdfAsync(Guid.NewGuid(), Guid.Empty);
        var diff = await client.GetSiteReportDiffAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.Empty);

        called.Should().BeFalse();
        list.Error.Code.Should().Be(SiteIntelligenceErrors.WorkspaceRequired.Code);
        get.Error.Code.Should().Be(SiteIntelligenceErrors.WorkspaceRequired.Code);
        pdf.Error.Code.Should().Be(SiteIntelligenceErrors.WorkspaceRequired.Code);
        diff.Error.Code.Should().Be(SiteIntelligenceErrors.WorkspaceRequired.Code);
    }

    /// <summary>
    /// GET do diff envia against e workspace e lê as três listas.
    /// </summary>
    [Fact]
    public async Task GetSiteReportDiffAsync_ShouldSendAgainstAndDeserializeDiff()
    {
        var workspaceId = Guid.NewGuid();
        var reportId = Guid.NewGuid();
        var againstId = Guid.NewGuid();
        var diff = new SiteReportDiffDto(
            reportId,
            againstId,
            workspaceId,
            "Seo",
            [new SiteFindingDto(Guid.NewGuid(), "Seo.MetaDescriptionMissing", "Medium", "https://cliente.example/", "Sem description.", "Incluir description.")],
            [new SiteFindingDto(Guid.NewGuid(), "Seo.TitleMissing", "High", "https://cliente.example/", "Sem title.", "Incluir title.")],
            [new SiteReportFindingSeverityChangeDto(Guid.NewGuid(), "Seo.H1Missing", "https://cliente.example/", "Low", "High", "Sem h1.", "Incluir h1.")]);

        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri!.PathAndQuery.Should().Be(
                $"/api/v1/site-reports/{reportId}/diff?against={againstId}&workspaceId={workspaceId}");
            return Json(Result<SiteReportDiffDto>.Success(diff));
        });

        var result = await CreateClient(handler).GetSiteReportDiffAsync(reportId, againstId, workspaceId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Entered.Should().ContainSingle(item => item.Code == "Seo.MetaDescriptionMissing");
        result.Value.Exited.Should().ContainSingle(item => item.Code == "Seo.TitleMissing");
        result.Value.SeverityChanged.Should().ContainSingle(item => item.CurrentSeverity == "High");
    }

    private SiteReportsClient CreateClient(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") }, _tenantStateProvider, _sessionStateProvider);

    private static HttpResponseMessage Json<T>(T payload, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json"),
        };

    private static SiteReportDto SampleReport(Guid workspaceId) =>
        new(
            Guid.Parse("9b2c1d70-4e5f-4a61-8c3d-2e1f0a9b8c7d"),
            workspaceId,
            "Seo",
            "Recorded",
            Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6"),
            3,
            true,
            new DateTime(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc),
            "Há title ausente na home.",
            [],
            [new SiteReportActionDto("Seo.TitleMissing", "Low", "High")],
            [
                new SiteFindingDto(
                    Guid.Parse("1a2b3c4d-5e6f-4789-8abc-def012345678"),
                    "Seo.TitleMissing",
                    "High",
                    "https://cliente.example/",
                    "A home não declara a tag title.",
                    "Incluir um title único com até 60 caracteres."),
            ],
            new SiteReportSpeedDto("NotMeasured", "MissingApiKey", null, null, null),
            false);
}
