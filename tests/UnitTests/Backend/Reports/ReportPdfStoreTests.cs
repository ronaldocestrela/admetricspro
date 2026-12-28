using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Application.Storage;
using BuildingBlocks.Infrastructure.MultiTenancy;
using BuildingBlocks.Infrastructure.Storage;
using FluentAssertions;
using Microsoft.Extensions.Options;
using UnitTests.Backend.ObjectStorage;
using Xunit;

namespace UnitTests.Backend.Reports;

/// <summary>
/// Testes do adaptador <see cref="ObjectStoreReportPdfStore"/> no kernel.
/// </summary>
public sealed class ReportPdfStoreTests
{
    private readonly Guid _tenantId = Guid.Parse("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa");
    private readonly Guid _workspaceId = Guid.Parse("bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb");
    private readonly Guid _reportId = Guid.Parse("cccccccccccccccccccccccccccccccc");

    /// <summary>
    /// A mesma combinação tenant/workspace/report deve produzir a chave padrão.
    /// </summary>
    [Fact]
    public void BuildObjectKey_DeveFormatarChavePadrao()
    {
        var store = CreateStore(_tenantId, new InMemoryObjectStore());
        var key = store.BuildObjectKey(_workspaceId, _reportId);
        key.Should().Be($"{_tenantId:N}/{_workspaceId:N}/{_reportId:N}.pdf");
        ReportPdfObjectKeyFormatter.Build(_tenantId, _workspaceId, _reportId).Should().Be(key);
        ObjectKey.Create(key, _tenantId).IsSuccess.Should().BeTrue();
    }

    /// <summary>
    /// Save grava o PDF no bucket de relatórios e devolve a chave.
    /// </summary>
    [Fact]
    public async Task SaveAsync_ComTenantDoContexto_DeveGravarNoBucketDeRelatorios()
    {
        var fake = new InMemoryObjectStore();
        var store = CreateStore(_tenantId, fake);

        await using var stream = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
        var result = await store.SaveAsync(_workspaceId, _reportId, stream, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var exists = await fake.ExistsAsync("admetricspro-reports", result.Value, CancellationToken.None);
        exists.Value.Should().BeTrue();

        var opened = await store.OpenReadAsync(result.Value, CancellationToken.None);
        opened.IsSuccess.Should().BeTrue();
        await using var read = opened.Value;
        using var buffer = new MemoryStream();
        await read.CopyToAsync(buffer);
        buffer.ToArray().Should().Equal(0x25, 0x50, 0x44, 0x46);
    }

    /// <summary>
    /// Chave de outro tenant deve falhar com Storage.KeyInvalid.
    /// </summary>
    [Fact]
    public async Task OpenReadAsync_ComChaveDeOutroTenant_DeveRetornarKeyInvalid()
    {
        var store = CreateStore(_tenantId, new InMemoryObjectStore());
        var foreignKey = $"{Guid.NewGuid():N}/{_workspaceId:N}/{_reportId:N}.pdf";

        var result = await store.OpenReadAsync(foreignKey, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(StorageErrors.KeyInvalid.Code);
    }

    private ObjectStoreReportPdfStore CreateStore(Guid tenantId, IObjectStore inner)
    {
        var accessor = new TenantContextAccessor
        {
            TenantContext = TenantContext.Create(tenantId, "slug", TenantResolutionSource.Header),
        };

        return new ObjectStoreReportPdfStore(
            inner,
            Options.Create(new ObjectStorageOptions { ReportsBucket = "admetricspro-reports" }),
            accessor);
    }
}
