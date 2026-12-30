using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF Core de <see cref="SiteReportAction"/> no schema siteintel.
/// </summary>
public sealed class SiteReportActionEntityTypeConfiguration : IEntityTypeConfiguration<SiteReportAction>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SiteReportAction> builder)
    {
        builder.ToTable("SiteReportActions");
        builder.HasKey(action => action.Id);

        builder.Property(action => action.FindingCode)
            .HasMaxLength(SiteIntelligenceLimits.MaxFindingCodeLength)
            .IsRequired();
        builder.Property(action => action.Effort)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();
        builder.Property(action => action.Impact)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        builder.Property<Guid>("SiteReportId");
        builder.HasIndex("SiteReportId");
    }
}
