using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF Core dos metadados de snapshot no schema siteintel. Sem coluna de bytes.
/// </summary>
public sealed class SiteCrawlSnapshotRecordEntityTypeConfiguration : IEntityTypeConfiguration<SiteCrawlSnapshotRecord>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SiteCrawlSnapshotRecord> builder)
    {
        builder.ToTable("SiteCrawlSnapshots");
        builder.HasKey(record => record.Id);
        builder.Property(record => record.WorkspaceId).IsRequired();
        builder.Property(record => record.SeedUrl)
            .HasMaxLength(SiteIntelligenceLimits.MaxUrlLength)
            .IsRequired();
        builder.Property(record => record.CapturedAtUtc).IsRequired();
        builder.Property(record => record.PagesCrawled).IsRequired();
        builder.Property(record => record.ObjectKey)
            .HasMaxLength(SiteIntelligenceLimits.MaxPdfObjectKeyLength)
            .IsRequired();
        builder.Property(record => record.SourceKind)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();
        builder.Property(record => record.SourceRunId).IsRequired();
        builder.HasIndex(record => new { record.WorkspaceId, record.CapturedAtUtc });
    }
}
