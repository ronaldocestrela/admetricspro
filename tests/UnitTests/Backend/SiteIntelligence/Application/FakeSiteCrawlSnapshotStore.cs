using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application;

/// <summary>
/// Store de snapshot em memória para testes de comando.
/// </summary>
internal sealed class FakeSiteCrawlSnapshotStore : ISiteCrawlSnapshotStore
{
    private readonly Dictionary<Guid, List<(DateTime CapturedAtUtc, SiteCrawlSnapshot Snapshot)>> _items = new();

    /// <summary>
    /// Relógio usado na janela de reuso. Padrão: agora UTC.
    /// </summary>
    public DateTime UtcNow { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Quando verdadeiro, <see cref="SaveAsync"/> devolve falha de escrita.
    /// </summary>
    public bool FailSave { get; set; }

    /// <summary>
    /// Quantidade de puts bem-sucedidos.
    /// </summary>
    public int SaveCount { get; private set; }

    /// <inheritdoc />
    public Task<Result> SaveAsync(
        Guid workspaceId,
        Guid runId,
        SiteReportKind sourceKind,
        SiteCrawlSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (FailSave)
        {
            return Task.FromResult(Result.Failure(BuildingBlocks.Application.Storage.StorageErrors.WriteFailed));
        }

        if (!_items.TryGetValue(workspaceId, out var list))
        {
            list = [];
            _items[workspaceId] = list;
        }

        list.Add((UtcNow, snapshot));
        SaveCount++;
        return Task.FromResult(Result.Success());
    }

    /// <inheritdoc />
    public Task<Result<SiteCrawlSnapshot>> LoadAsync(
        string objectKey,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<SiteCrawlSnapshot>.Failure(BuildingBlocks.Application.Storage.StorageErrors.ObjectNotFound));

    /// <inheritdoc />
    public Task<Result<SiteCrawlSnapshot?>> TryGetReusableAsync(
        Guid workspaceId,
        string seedUrl,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_items.TryGetValue(workspaceId, out var list) || list.Count == 0)
        {
            return Task.FromResult(Result<SiteCrawlSnapshot?>.Success(null));
        }

        var latest = list[^1];
        if (UtcNow - latest.CapturedAtUtc >= TimeSpan.FromHours(SiteIntelligenceLimits.CrawlSnapshotReuseHours)
            || !string.Equals(latest.Snapshot.SeedUrl, seedUrl, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(Result<SiteCrawlSnapshot?>.Success(null));
        }

        return Task.FromResult(Result<SiteCrawlSnapshot?>.Success(latest.Snapshot));
    }

    /// <summary>
    /// Injeta um snapshot já capturado, para testes de reuso.
    /// </summary>
    public void Seed(Guid workspaceId, SiteCrawlSnapshot snapshot, DateTime capturedAtUtc)
    {
        if (!_items.TryGetValue(workspaceId, out var list))
        {
            list = [];
            _items[workspaceId] = list;
        }

        list.Add((capturedAtUtc, snapshot));
    }
}
