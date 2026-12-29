using System.Text;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Domain.Tenants;
using BuildingBlocks.Infrastructure.MultiTenancy;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Domain.Reports;
using SiteIntelligence.Infrastructure.Crawl;
using UnitTests.Backend.ObjectStorage;

namespace UnitTests.Backend.SiteIntelligence.Application;

/// <summary>
/// Testes do store de snapshot: JSON no bucket de relatórios e metadados no SQL (Subfase 4.2).
/// </summary>
public sealed class SiteCrawlSnapshotStoreTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid RunId = Guid.Parse("3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910");
    private const string SeedUrl = "https://cliente.example/";

    private readonly InMemoryObjectStore _objects = new();
    private readonly InMemorySiteCrawlSnapshotRepository _records = new();
    private readonly ISiteIntelligenceUnitOfWork _unitOfWork = Substitute.For<ISiteIntelligenceUnitOfWork>();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 28, 15, 0, 0, TimeSpan.Zero));

    /// <summary>
    /// Inicializa o commit em memória.
    /// </summary>
    public SiteCrawlSnapshotStoreTests()
    {
        _unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(1));
    }

    /// <summary>
    /// Round-trip preserva páginas, robots, sitemap, llms.txt e achados de coleta.
    /// </summary>
    [Fact]
    public async Task SaveAndLoad_DevePreservarSnapshotCompleto()
    {
        var store = CreateStore(_objects);
        var snapshot = SampleSnapshot();

        var saved = await store.SaveAsync(WorkspaceId, RunId, SiteReportKind.Seo, snapshot, CancellationToken.None);
        saved.IsSuccess.Should().BeTrue();
        _records.Items.Should().ContainSingle();
        var key = _records.Items[0].ObjectKey;
        key.Should().Be($"{TenantId:N}/{WorkspaceId:N}/crawl/{_records.Items[0].Id:N}.json");
        ObjectKey.Create(key, TenantId).IsSuccess.Should().BeTrue();

        var loaded = await store.LoadAsync(key, CancellationToken.None);
        loaded.IsSuccess.Should().BeTrue();
        loaded.Value.SeedUrl.Should().Be(SeedUrl);
        loaded.Value.Pages.Should().ContainSingle(page => page.Url == SeedUrl && page.Body!.Contains("<html", StringComparison.Ordinal));
        loaded.Value.RobotsTxt.Should().Be("User-agent: *\nDisallow:");
        loaded.Value.SitemapXml.Should().Contain("cliente.example");
        loaded.Value.LlmsTxt.Should().Be("# Clinica Aurora");
        loaded.Value.Findings.Should().ContainSingle(finding => finding.Code == "Site.HttpError");
        loaded.Value.PagesCrawled.Should().Be(1);
        loaded.Value.LimitReached.Should().BeFalse();
    }

    /// <summary>
    /// Falha de put devolve Storage.WriteFailed e não grava linha SQL.
    /// </summary>
    [Fact]
    public async Task SaveAsync_QuandoPutFalha_NaoDeveGravarMetadados()
    {
        var store = CreateStore(new FailingPutObjectStore());

        var saved = await store.SaveAsync(WorkspaceId, RunId, SiteReportKind.Seo, SampleSnapshot(), CancellationToken.None);

        saved.IsFailure.Should().BeTrue();
        saved.Error.Code.Should().Be(StorageErrors.WriteFailed.Code);
        saved.Error.Description.Should().NotContain("admetricspro-reports");
        saved.Error.Description.Should().NotContain("minio");
        _records.Items.Should().BeEmpty();
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Objeto ausente devolve Storage.ObjectNotFound sem vazar bucket.
    /// </summary>
    [Fact]
    public async Task LoadAsync_QuandoObjetoAusente_DeveRetornarObjectNotFound()
    {
        var store = CreateStore(_objects);
        var key = $"{TenantId:N}/{WorkspaceId:N}/crawl/{Guid.NewGuid():N}.json";

        var loaded = await store.LoadAsync(key, CancellationToken.None);

        loaded.IsFailure.Should().BeTrue();
        loaded.Error.Code.Should().Be(StorageErrors.ObjectNotFound.Code);
        loaded.Error.Description.Should().NotContain("admetricspro-reports");
        loaded.Error.Description.Should().NotContain("minio");
    }

    /// <summary>
    /// JSON inválido devolve Storage.ReadFailed sem vazar bucket.
    /// </summary>
    [Fact]
    public async Task LoadAsync_QuandoJsonInvalido_DeveRetornarReadFailed()
    {
        var store = CreateStore(_objects);
        var key = $"{TenantId:N}/{WorkspaceId:N}/crawl/{Guid.NewGuid():N}.json";
        await _objects.PutAsync(
            "admetricspro-reports",
            key,
            new MemoryStream(Encoding.UTF8.GetBytes("{nao-e-snapshot")),
            "application/json",
            CancellationToken.None);

        var loaded = await store.LoadAsync(key, CancellationToken.None);

        loaded.IsFailure.Should().BeTrue();
        loaded.Error.Code.Should().Be(StorageErrors.ReadFailed.Code);
        loaded.Error.Description.Should().NotContain("admetricspro-reports");
    }

    /// <summary>
    /// Snapshot com menos de 24 horas e a mesma semente é reutilizável.
    /// </summary>
    [Fact]
    public async Task TryGetReusableAsync_QuandoRecenteEMesmaSemente_DeveDevolverSnapshot()
    {
        var store = CreateStore(_objects);
        await store.SaveAsync(WorkspaceId, RunId, SiteReportKind.Seo, SampleSnapshot(), CancellationToken.None);
        _clock.Advance(TimeSpan.FromHours(23));

        var reusable = await store.TryGetReusableAsync(WorkspaceId, SeedUrl, CancellationToken.None);

        reusable.IsSuccess.Should().BeTrue();
        reusable.Value.Should().NotBeNull();
        reusable.Value!.LlmsTxt.Should().Be("# Clinica Aurora");
    }

    /// <summary>
    /// Snapshot com 24 horas ou mais, semente diferente ou objeto sumido não é reutilizado.
    /// </summary>
    [Fact]
    public async Task TryGetReusableAsync_QuandoExpiradoOuDivergente_DeveDevolverNulo()
    {
        var store = CreateStore(_objects);
        await store.SaveAsync(WorkspaceId, RunId, SiteReportKind.Seo, SampleSnapshot(), CancellationToken.None);

        var otherSeed = await store.TryGetReusableAsync(WorkspaceId, "https://outro.example/", CancellationToken.None);
        otherSeed.IsSuccess.Should().BeTrue();
        otherSeed.Value.Should().BeNull();

        _clock.Advance(TimeSpan.FromHours(24));
        var expired = await store.TryGetReusableAsync(WorkspaceId, SeedUrl, CancellationToken.None);
        expired.IsSuccess.Should().BeTrue();
        expired.Value.Should().BeNull();
    }

    /// <summary>
    /// Objeto sumido depois do metadado não é reutilizado e não falha a consulta.
    /// </summary>
    [Fact]
    public async Task TryGetReusableAsync_QuandoObjetoSumiu_DeveDevolverNulo()
    {
        var store = CreateStore(_objects);
        await store.SaveAsync(WorkspaceId, RunId, SiteReportKind.Seo, SampleSnapshot(), CancellationToken.None);
        var key = _records.Items[0].ObjectKey;
        await _objects.DeleteAsync("admetricspro-reports", key, CancellationToken.None);

        var reusable = await store.TryGetReusableAsync(WorkspaceId, SeedUrl, CancellationToken.None);

        reusable.IsSuccess.Should().BeTrue();
        reusable.Value.Should().BeNull();
    }

    private ObjectStoreSiteCrawlSnapshotStore CreateStore(IObjectStore objects)
    {
        var tenants = Substitute.For<ITenantContextAccessor>();
        tenants.TenantContext.Returns(TenantContext.Create(TenantId, null, TenantResolutionSource.Header));
        return new ObjectStoreSiteCrawlSnapshotStore(
            objects,
            Options.Create(new BuildingBlocks.Infrastructure.Storage.ObjectStorageOptions()),
            tenants,
            _records,
            _unitOfWork,
            _clock);
    }

    private static SiteCrawlSnapshot SampleSnapshot()
    {
        var finding = SiteFinding.Create(
            "Site.HttpError",
            SiteFindingSeverity.Medium,
            "https://cliente.example/quebrada",
            "A URL coletada devolveu status 404.",
            "Corrigir o link interno ou remover a URL do sitemap.").Value;
        return new SiteCrawlSnapshot(
            SeedUrl,
            [
                new SiteCrawledPage(SeedUrl, 200, "text/html", "<html><body>oferta</body></html>", true),
            ],
            "User-agent: *\nDisallow:",
            "<urlset><url><loc>https://cliente.example/</loc></url></urlset>",
            [finding],
            1,
            false,
            "# Clinica Aurora");
    }

    private sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan delta) => _utcNow += delta;
    }

    private sealed class FailingPutObjectStore : IObjectStore
    {
        public Task<Result> PutAsync(string bucket, string key, Stream content, string contentType, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Failure(StorageErrors.WriteFailed));

        public Task<Result<Stream>> OpenReadAsync(string bucket, string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<Stream>.Failure(StorageErrors.ObjectNotFound));

        public Task<Result> DeleteAsync(string bucket, string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());

        public Task<Result<bool>> ExistsAsync(string bucket, string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<bool>.Success(false));

        public Task<Result<long?>> GetContentLengthAsync(string bucket, string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<long?>.Success(null));

        public Task<Result> DeletePrefixAsync(string bucket, string prefix, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());
    }
}

/// <summary>
/// Repositório em memória dos metadados de snapshot.
/// </summary>
internal sealed class InMemorySiteCrawlSnapshotRepository : ISiteCrawlSnapshotRepository
{
    public List<SiteCrawlSnapshotRecord> Items { get; } = [];

    /// <inheritdoc />
    public Task AddAsync(SiteCrawlSnapshotRecord record, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Items.Add(record);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<SiteCrawlSnapshotRecord?> GetLatestByWorkspaceAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var latest = Items
            .Where(item => item.WorkspaceId == workspaceId)
            .OrderByDescending(item => item.CapturedAtUtc)
            .FirstOrDefault();
        return Task.FromResult(latest);
    }
}
