using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Contracts.Reports;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using WebApi.Controllers.v1;
using Xunit;

namespace AcceptanceTests.Endpoints;

/// <summary>
/// Testes de aceitação para GET /api/v1/site-reports (Subfase 3.2).
/// </summary>
public sealed class SiteReportsEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private static readonly Guid TestTenantId = Guid.NewGuid();
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private const string JwtTestKey = "site-reports-endpoint-test-jwt-key-32ch";

    /// <summary>
    /// Inicializa a suíte com a fábrica Web.
    /// </summary>
    /// <param name="factory">Fábrica de aplicação.</param>
    public SiteReportsEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Sem autenticação o GET por id retorna 401.
    /// </summary>
    [Fact]
    public async Task GetReport_WithoutAuthentication_ShouldReturnUnauthorized()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync($"/api/v1/site-reports/{Guid.NewGuid()}?workspaceId={Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var envelope = await response.Content.ReadFromJsonAsync<Result<SiteReportDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Auth.Unauthorized");
    }

    /// <summary>
    /// Sem agents.read o GET retorna 403.
    /// </summary>
    [Fact]
    public async Task GetReport_WithoutPermission_ShouldReturnForbidden()
    {
        var client = CreateHost(allowRead: false, seed: null).Client;
        var response = await client.GetAsync($"/api/v1/site-reports/{Guid.NewGuid()}?workspaceId={Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var envelope = await response.Content.ReadFromJsonAsync<Result<SiteReportDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be("Auth.Forbidden");
    }

    /// <summary>
    /// Workspace vazio retorna 400 Site.WorkspaceRequired.
    /// </summary>
    [Fact]
    public async Task GetReport_WhenWorkspaceEmpty_ShouldReturnBadRequest()
    {
        var client = CreateHost(allowRead: true, seed: null).Client;
        var response = await client.GetAsync($"/api/v1/site-reports/{Guid.NewGuid()}?workspaceId={Guid.Empty}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var envelope = await response.Content.ReadFromJsonAsync<Result<SiteReportDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(SiteIntelligenceErrors.WorkspaceRequired.Code);
    }

    /// <summary>
    /// Relatório inexistente retorna 404 Site.ReportNotFound.
    /// </summary>
    [Fact]
    public async Task GetReport_WhenMissing_ShouldReturnNotFound()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateHost(allowRead: true, seed: null).Client;
        var response = await client.GetAsync($"/api/v1/site-reports/{Guid.NewGuid()}?workspaceId={workspaceId}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var envelope = await response.Content.ReadFromJsonAsync<Result<SiteReportDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(SiteIntelligenceErrors.ReportNotFound.Code);
    }

    /// <summary>
    /// Relatório válido devolve 200 com achados, sumário e avisos.
    /// </summary>
    [Fact]
    public async Task GetReport_WhenPresent_ShouldReturnFindingsSummaryAndWarnings()
    {
        var workspaceId = Guid.NewGuid();
        var report = SeedReport(workspaceId, summaryUnavailable: true);
        var host = CreateHost(allowRead: true, seed: report);
        var response = await host.Client.GetAsync($"/api/v1/site-reports/{report.Id}?workspaceId={workspaceId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync();
        json.Should().NotContain("prompt");
        json.Should().NotContain("<html");
        var envelope = JsonSerializer.Deserialize<Result<SiteReportDto>>(json, JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.Id.Should().Be(report.Id);
        envelope.Value.Kind.Should().Be("Seo");
        envelope.Value.Summary.Should().BeNull();
        envelope.Value.Warnings.Should().Contain("Site.SummaryUnavailable");
        envelope.Value.Findings.Should().ContainSingle(item => item.Code == SeoFindingCodes.TitleMissing);
        envelope.Value.PdfAvailable.Should().BeFalse();
    }

    /// <summary>
    /// Lista por workspace e kind devolve 200 e omite descartados.
    /// </summary>
    [Fact]
    public async Task ListReports_WhenPresent_ShouldReturnOkWithoutDiscarded()
    {
        var workspaceId = Guid.NewGuid();
        var report = SeedReport(workspaceId, summaryUnavailable: false);
        var discarded = SeedReport(workspaceId, summaryUnavailable: false);
        discarded.MarkDiscarded().IsSuccess.Should().BeTrue();
        var host = CreateHost(allowRead: true, seed: report, extra: discarded);
        var response = await host.Client.GetAsync($"/api/v1/site-reports?workspaceId={workspaceId}&kind=Seo");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.Content.ReadFromJsonAsync<Result<IReadOnlyList<SiteReportDto>>>(JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.Should().ContainSingle(item => item.Id == report.Id);
        envelope.Value.Should().NotContain(item => item.Id == discarded.Id);
    }

    /// <summary>
    /// Lista kind=Geo devolve o relatório GEO com o achado de llms.txt ausente.
    /// </summary>
    [Fact]
    public async Task ListReports_WhenKindGeo_ShouldReturnGeoFindings()
    {
        var workspaceId = Guid.NewGuid();
        var finding = SiteFinding.Create(
            GeoFindingCodes.LlmsTxtMissing,
            SiteFindingSeverity.Medium,
            "https://cliente.example/",
            "O arquivo llms.txt não foi encontrado na raiz do site.",
            "Publicar llms.txt na raiz descrevendo a marca e a oferta.").Value;
        var report = SiteReport.Create(workspaceId, SiteReportKind.Geo, Guid.NewGuid(), 1, true, [finding]).Value;
        report.MarkSummaryUnavailable().IsSuccess.Should().BeTrue();
        var host = CreateHost(allowRead: true, seed: report);
        var response = await host.Client.GetAsync($"/api/v1/site-reports?workspaceId={workspaceId}&kind=Geo");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.Content.ReadFromJsonAsync<Result<IReadOnlyList<SiteReportDto>>>(JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.Should().ContainSingle(item => item.Id == report.Id && item.Kind == "Geo");
        envelope.Value[0].Findings.Should().ContainSingle(item => item.Code == GeoFindingCodes.LlmsTxtMissing);
        envelope.Value[0].Warnings.Should().Contain("Site.SummaryUnavailable");
    }

    /// <summary>
    /// Kind inválido na lista retorna 400.
    /// </summary>
    [Fact]
    public async Task ListReports_WhenKindInvalid_ShouldReturnBadRequest()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateHost(allowRead: true, seed: null).Client;
        var response = await client.GetAsync($"/api/v1/site-reports?workspaceId={workspaceId}&kind=seo");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var envelope = await response.Content.ReadFromJsonAsync<Result<IReadOnlyList<SiteReportDto>>>(JsonOptions);
        envelope!.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
    }

    /// <summary>
    /// Os GETs declaram EndpointSummary e os status HTTP do contrato.
    /// </summary>
    [Fact]
    public void SiteReports_ShouldDeclareOpenApiAttributes()
    {
        AssertOpenApi(typeof(SiteReportsController).GetMethod(nameof(SiteReportsController.GetReport)), notFound: true);
        AssertOpenApi(typeof(SiteReportsController).GetMethod(nameof(SiteReportsController.GetDiff)), notFound: true);
        AssertOpenApi(typeof(SiteReportsController).GetMethod(nameof(SiteReportsController.ListReports)), notFound: false);
        AssertOpenApi(typeof(SiteReportsController).GetMethod(nameof(SiteReportsController.DownloadPdf)), notFound: true);
    }

    /// <summary>
    /// Diff de dois relatórios Seo devolve entered, exited e severityChanged.
    /// </summary>
    [Fact]
    public async Task GetDiff_WhenSameKind_ShouldReturnFindingChanges()
    {
        var workspaceId = Guid.NewGuid();
        var against = SeedReport(workspaceId, summaryUnavailable: false);
        var entered = SiteFinding.Create(
            SeoFindingCodes.MetaDescriptionMissing,
            SiteFindingSeverity.Medium,
            "https://cliente.example/",
            "A home não declara meta description.",
            "Incluir meta description com até 160 caracteres.").Value;
        var current = SiteReport.Create(workspaceId, SiteReportKind.Seo, Guid.NewGuid(), 1, true, [entered]).Value;
        var host = CreateHost(allowRead: true, seed: current, extra: against);
        var response = await host.Client.GetAsync(
            $"/api/v1/site-reports/{current.Id}/diff?against={against.Id}&workspaceId={workspaceId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync();
        json.Should().NotContain("prompt");
        json.Should().NotContain("<html");
        var envelope = JsonSerializer.Deserialize<Result<SiteReportDiffDto>>(json, JsonOptions);
        envelope!.IsSuccess.Should().BeTrue();
        envelope.Value.ReportId.Should().Be(current.Id);
        envelope.Value.AgainstReportId.Should().Be(against.Id);
        envelope.Value.Kind.Should().Be("Seo");
        envelope.Value.Entered.Should().ContainSingle(item => item.Code == SeoFindingCodes.MetaDescriptionMissing);
        envelope.Value.Exited.Should().ContainSingle(item => item.Code == SeoFindingCodes.TitleMissing);
    }

    /// <summary>
    /// Diff entre kinds diferentes retorna 400 Site.ReportInvalid.
    /// </summary>
    [Fact]
    public async Task GetDiff_WhenKindsDiffer_ShouldReturnBadRequest()
    {
        var workspaceId = Guid.NewGuid();
        var seo = SeedReport(workspaceId, summaryUnavailable: false);
        var geoFinding = SiteFinding.Create(
            GeoFindingCodes.LlmsTxtMissing,
            SiteFindingSeverity.Medium,
            "https://cliente.example/",
            "O arquivo llms.txt não foi encontrado na raiz do site.",
            "Publicar llms.txt na raiz descrevendo a marca e a oferta.").Value;
        var geo = SiteReport.Create(workspaceId, SiteReportKind.Geo, Guid.NewGuid(), 1, true, [geoFinding]).Value;
        var host = CreateHost(allowRead: true, seed: seo, extra: geo);
        var response = await host.Client.GetAsync(
            $"/api/v1/site-reports/{seo.Id}/diff?against={geo.Id}&workspaceId={workspaceId}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var envelope = await response.Content.ReadFromJsonAsync<Result<SiteReportDiffDto>>(JsonOptions);
        envelope!.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
    }

    /// <summary>
    /// Sem autenticação o GET do diff retorna 401.
    /// </summary>
    [Fact]
    public async Task GetDiff_WithoutAuthentication_ShouldReturnUnauthorized()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync(
            $"/api/v1/site-reports/{Guid.NewGuid()}/diff?against={Guid.NewGuid()}&workspaceId={Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>
    /// Sem autenticação o GET do PDF retorna 401.
    /// </summary>
    [Fact]
    public async Task DownloadPdf_WithoutAuthentication_ShouldReturnUnauthorized()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync($"/api/v1/site-reports/{Guid.NewGuid()}/pdf?workspaceId={Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>
    /// Sem agents.read o GET do PDF retorna 403.
    /// </summary>
    [Fact]
    public async Task DownloadPdf_WithoutPermission_ShouldReturnForbidden()
    {
        var client = CreateHost(allowRead: false, seed: null).Client;
        var response = await client.GetAsync($"/api/v1/site-reports/{Guid.NewGuid()}/pdf?workspaceId={Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    /// <summary>
    /// Relatório inexistente no GET do PDF retorna 404.
    /// </summary>
    [Fact]
    public async Task DownloadPdf_WhenMissing_ShouldReturnNotFound()
    {
        var workspaceId = Guid.NewGuid();
        var client = CreateHost(allowRead: true, seed: null).Client;
        var response = await client.GetAsync($"/api/v1/site-reports/{Guid.NewGuid()}/pdf?workspaceId={workspaceId}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var envelope = await response.Content.ReadFromJsonAsync<Result>(JsonOptions);
        envelope!.Error.Code.Should().Be(SiteIntelligenceErrors.ReportNotFound.Code);
    }

    /// <summary>
    /// Relatório com PDF gravado devolve application/pdf sem URL de storage.
    /// </summary>
    [Fact]
    public async Task DownloadPdf_WhenKeyPresent_ShouldReturnPdfBytes()
    {
        var workspaceId = Guid.NewGuid();
        var report = SeedReport(workspaceId, summaryUnavailable: true);
        var key = $"{TestTenantId:N}/{workspaceId:N}/{report.Id:N}.pdf";
        report.AssignPdfObjectKey(key).IsSuccess.Should().BeTrue();
        var host = CreateHost(allowRead: true, seed: report, pdfBytes: [0x25, 0x50, 0x44, 0x46], pdfKey: key);
        var response = await host.Client.GetAsync($"/api/v1/site-reports/{report.Id}/pdf?workspaceId={workspaceId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        bytes.Should().Equal(0x25, 0x50, 0x44, 0x46);
        var text = System.Text.Encoding.UTF8.GetString(bytes);
        text.Should().NotContain("minio");
        text.Should().NotContain("9000");
    }

    private static void AssertOpenApi(MethodInfo? method, bool notFound)
    {
        method.Should().NotBeNull();
        method!.GetCustomAttributes<EndpointSummaryAttribute>().Should().NotBeEmpty();
        var produces = method.GetCustomAttributes<ProducesResponseTypeAttribute>().ToList();
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status200OK);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status400BadRequest);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status401Unauthorized);
        produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status403Forbidden);
        if (notFound)
        {
            produces.Should().Contain(attribute => attribute.StatusCode == StatusCodes.Status404NotFound);
        }
    }

    private ReportHost CreateHost(
        bool allowRead,
        SiteReport? seed,
        SiteReport? extra = null,
        byte[]? pdfBytes = null,
        string? pdfKey = null)
    {
        var reports = new InMemorySiteReportRepository();
        if (seed is not null)
        {
            reports.Items.Add(seed);
        }

        if (extra is not null)
        {
            reports.Items.Add(extra);
        }

        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["TenantJwt:SecretKey"] = JwtTestKey }));
            builder.ConfigureServices(services =>
            {
                services.AddScoped<Tenants.Application.Rbac.Services.IPermissionEvaluator>(_ =>
                    new TestPermissionEvaluator(allowRead));
                services.AddScoped<Tenants.Application.Squads.Services.IUserPortfolioService>(sp =>
                    ActivatorUtilities.CreateInstance<TestPortfolio>(sp));
                services.AddScoped<ISiteReportRepository>(_ => reports);
                if (pdfBytes is not null && pdfKey is not null)
                {
                    var pdfStore = new FixedPdfStore(pdfKey, pdfBytes);
                    services.AddScoped<BuildingBlocks.Application.Storage.IReportPdfStore>(_ => pdfStore);
                }
            });
        }).CreateClient();

        client.DefaultRequestHeaders.Add("X-Tenant-Id", TestTenantId.ToString());
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateJwt());
        return new ReportHost(client);
    }

    private static SiteReport SeedReport(Guid workspaceId, bool summaryUnavailable)
    {
        var finding = SiteFinding.Create(
            SeoFindingCodes.TitleMissing,
            SiteFindingSeverity.High,
            "https://cliente.example/",
            "A home não declara a tag title.",
            "Incluir um title único com até 60 caracteres.").Value;
        var report = SiteReport.Create(workspaceId, SiteReportKind.Seo, Guid.NewGuid(), 1, true, [finding]).Value;
        if (summaryUnavailable)
        {
            report.MarkSummaryUnavailable().IsSuccess.Should().BeTrue();
        }
        else
        {
            report.ApplySynthesis("A home perde indexação por title ausente.", [], 12).IsSuccess.Should().BeTrue();
        }

        return report;
    }

    private static string CreateJwt() => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
        issuer: "AdMetricsPro.Tenants",
        audience: "AdMetricsPro.ClientApp",
        claims:
        [
            new Claim("sub", Guid.NewGuid().ToString()),
            new Claim("tenant_id", TestTenantId.ToString())
        ],
        expires: DateTime.UtcNow.AddMinutes(10),
        signingCredentials: new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(JwtTestKey)),
            SecurityAlgorithms.HmacSha256)));

    private sealed record ReportHost(HttpClient Client);

    private sealed class TestPermissionEvaluator(bool allowRead) : Tenants.Application.Rbac.Services.IPermissionEvaluator
    {
        public Task<Result<bool>> HasPermissionAsync(
            Guid userId,
            TenantPermission permission,
            Tenants.Application.Rbac.Models.PermissionContext? context = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<bool>.Success(permission == TenantPermission.AgentsRead && allowRead));

        public IReadOnlySet<TenantPermission> GetPermissionsForRole(TenantRole role) =>
            new HashSet<TenantPermission>();

        public Task<Result<IReadOnlySet<TenantPermission>>> GetPermissionsForUserAsync(
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<IReadOnlySet<TenantPermission>>.Success(new HashSet<TenantPermission>()));
    }

    private sealed class TestPortfolio : Tenants.Application.Squads.Services.IUserPortfolioService
    {
        public Task<Result<bool>> HasAccessToWorkspaceAsync(Guid userId, Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<bool>.Success(true));

        public Task<Result<IReadOnlyList<Guid>>> GetAccessibleWorkspaceIdsAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<IReadOnlyList<Guid>>.Success(Array.Empty<Guid>()));
    }

    private sealed class FixedPdfStore(string key, byte[] bytes) : BuildingBlocks.Application.Storage.IReportPdfStore
    {
        public string BuildObjectKey(Guid workspaceId, Guid reportId) => key;

        public Task<Result<string>> SaveAsync(
            Guid workspaceId,
            Guid reportId,
            Stream content,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<string>.Success(key));

        public Task<Result<Stream>> OpenReadAsync(string objectKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(objectKey == key
                ? Result<Stream>.Success<Stream>(new MemoryStream(bytes))
                : Result<Stream>.Failure(BuildingBlocks.Application.Storage.StorageErrors.ObjectNotFound));

        public Task<Result> DeleteAsync(string objectKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());

        public Task<Result<long?>> GetContentLengthAsync(string objectKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<long?>.Success(objectKey == key ? bytes.Length : null));
    }

    private sealed class InMemorySiteReportRepository : ISiteReportRepository
    {
        public List<SiteReport> Items { get; } = [];

        public Task<SiteReport?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(report => report.Id == id));

        public Task<SiteReport?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
            GetByIdAsync(id, cancellationToken);

        public Task<SiteReport?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(report => report.RunId == runId));

        public Task<SiteReport?> GetByRunIdForUpdateAsync(Guid runId, CancellationToken cancellationToken = default) =>
            GetByRunIdAsync(runId, cancellationToken);

        public Task AddAsync(SiteReport report, CancellationToken cancellationToken = default)
        {
            Items.Add(report);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(SiteReport report, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<SiteReport>> ListByWorkspaceAndKindAsync(
            Guid workspaceId,
            SiteReportKind kind,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<SiteReport> listed = Items
                .Where(report =>
                    report.WorkspaceId == workspaceId
                    && report.Kind == kind
                    && report.Status != SiteReportStatus.Discarded)
                .ToList();
            return Task.FromResult(listed);
        }
    }
}
