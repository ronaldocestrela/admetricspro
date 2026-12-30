using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Infrastructure.Storage;
using Microsoft.Extensions.Options;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Infrastructure.Crawl;

/// <summary>
/// Grava o JSON do snapshot no bucket de relatórios e os metadados no schema siteintel.
/// </summary>
public sealed class ObjectStoreSiteCrawlSnapshotStore : ISiteCrawlSnapshotStore
{
    private const string JsonContentType = "application/json";

    private readonly IObjectStore _objectStore;
    private readonly ObjectStorageOptions _objectStorageOptions;
    private readonly ITenantContextAccessor _tenantContextAccessor;
    private readonly ISiteCrawlSnapshotRepository _records;
    private readonly ISiteIntelligenceUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>
    /// Inicializa o store com object storage, tenant, repositório e relógio.
    /// </summary>
    /// <param name="objectStore">Porta de objetos. Sem SDK S3 nesta classe além da porta.</param>
    /// <param name="objectStorageOptions">Bucket de relatórios.</param>
    /// <param name="tenantContextAccessor">Contexto multitenant da requisição.</param>
    /// <param name="records">Metadados no SQL do tenant.</param>
    /// <param name="unitOfWork">Commit do schema siteintel.</param>
    /// <param name="clock">Relógio UTC da janela de 24 horas.</param>
    public ObjectStoreSiteCrawlSnapshotStore(
        IObjectStore objectStore,
        IOptions<ObjectStorageOptions> objectStorageOptions,
        ITenantContextAccessor tenantContextAccessor,
        ISiteCrawlSnapshotRepository records,
        ISiteIntelligenceUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _objectStore = objectStore ?? throw new ArgumentNullException(nameof(objectStore));
        _objectStorageOptions = objectStorageOptions?.Value ?? throw new ArgumentNullException(nameof(objectStorageOptions));
        _tenantContextAccessor = tenantContextAccessor ?? throw new ArgumentNullException(nameof(tenantContextAccessor));
        _records = records ?? throw new ArgumentNullException(nameof(records));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    /// <inheritdoc />
    public async Task<Result> SaveAsync(
        Guid workspaceId,
        Guid runId,
        SiteReportKind sourceKind,
        SiteCrawlSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        cancellationToken.ThrowIfCancellationRequested();

        if (workspaceId == Guid.Empty)
        {
            return Result.Failure(SiteIntelligenceErrors.WorkspaceRequired);
        }

        var tenantId = _tenantContextAccessor.TenantContext?.TenantId;
        if (tenantId is null || tenantId == Guid.Empty)
        {
            return Result.Failure(StorageErrors.KeyInvalid);
        }

        var snapshotId = Guid.NewGuid();
        var key = $"{tenantId.Value:N}/{workspaceId:N}/crawl/{snapshotId:N}.json";
        var keyCheck = ObjectKey.Create(key, tenantId.Value);
        if (keyCheck.IsFailure)
        {
            return Result.Failure(keyCheck.Error);
        }

        var bytes = SiteCrawlSnapshotSerializer.Serialize(snapshot);
        await using var stream = new MemoryStream(bytes, writable: false);
        var put = await _objectStore.PutAsync(
            _objectStorageOptions.ReportsBucket,
            keyCheck.Value.Value,
            stream,
            JsonContentType,
            cancellationToken);
        if (put.IsFailure)
        {
            return Result.Failure(put.Error);
        }

        var created = SiteCrawlSnapshotRecord.Create(
            workspaceId,
            snapshot.SeedUrl,
            _clock.GetUtcNow().UtcDateTime,
            snapshot.PagesCrawled,
            keyCheck.Value.Value,
            sourceKind,
            runId,
            snapshotId);
        if (created.IsFailure)
        {
            await _objectStore.DeleteAsync(_objectStorageOptions.ReportsBucket, keyCheck.Value.Value, cancellationToken);
            return Result.Failure(created.Error);
        }

        await _records.AddAsync(created.Value, cancellationToken);
        try
        {
            await _unitOfWork.CommitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            await _objectStore.DeleteAsync(_objectStorageOptions.ReportsBucket, keyCheck.Value.Value, CancellationToken.None);
            throw;
        }
        catch (Exception)
        {
            await _objectStore.DeleteAsync(_objectStorageOptions.ReportsBucket, keyCheck.Value.Value, cancellationToken);
            return Result.Failure(StorageErrors.WriteFailed);
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<SiteCrawlSnapshot>> LoadAsync(
        string objectKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tenantId = _tenantContextAccessor.TenantContext?.TenantId;
        if (tenantId is null || tenantId == Guid.Empty)
        {
            return Result<SiteCrawlSnapshot>.Failure(StorageErrors.KeyInvalid);
        }

        var keyCheck = ObjectKey.Create(objectKey, tenantId.Value);
        if (keyCheck.IsFailure)
        {
            return Result<SiteCrawlSnapshot>.Failure(keyCheck.Error);
        }

        var opened = await _objectStore.OpenReadAsync(
            _objectStorageOptions.ReportsBucket,
            keyCheck.Value.Value,
            cancellationToken);
        if (opened.IsFailure)
        {
            return Result<SiteCrawlSnapshot>.Failure(opened.Error);
        }

        await using var stream = opened.Value;
        using var buffer = new MemoryStream();
        try
        {
            await stream.CopyToAsync(buffer, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return Result<SiteCrawlSnapshot>.Failure(StorageErrors.ReadFailed);
        }

        var deserialized = SiteCrawlSnapshotSerializer.Deserialize(buffer.ToArray());
        return deserialized.IsFailure
            ? Result<SiteCrawlSnapshot>.Failure(StorageErrors.ReadFailed)
            : deserialized;
    }

    /// <inheritdoc />
    public async Task<Result<SiteCrawlSnapshot?>> TryGetReusableAsync(
        Guid workspaceId,
        string seedUrl,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (workspaceId == Guid.Empty)
        {
            return Result<SiteCrawlSnapshot?>.Failure(SiteIntelligenceErrors.WorkspaceRequired);
        }

        var latest = await _records.GetLatestByWorkspaceAsync(workspaceId, cancellationToken);
        if (latest is null)
        {
            return Result<SiteCrawlSnapshot?>.Success(null);
        }

        var age = _clock.GetUtcNow().UtcDateTime - latest.CapturedAtUtc;
        if (age >= TimeSpan.FromHours(SiteIntelligenceLimits.CrawlSnapshotReuseHours))
        {
            return Result<SiteCrawlSnapshot?>.Success(null);
        }

        if (!string.Equals(latest.SeedUrl, seedUrl?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return Result<SiteCrawlSnapshot?>.Success(null);
        }

        var loaded = await LoadAsync(latest.ObjectKey, cancellationToken);
        return loaded.IsFailure
            ? Result<SiteCrawlSnapshot?>.Success(null)
            : Result<SiteCrawlSnapshot?>.Success(loaded.Value);
    }
}
