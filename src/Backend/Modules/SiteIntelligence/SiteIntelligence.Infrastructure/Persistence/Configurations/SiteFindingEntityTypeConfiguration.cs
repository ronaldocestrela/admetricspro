using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF Core de <see cref="SiteFinding"/> no schema siteintel.
/// </summary>
public sealed class SiteFindingEntityTypeConfiguration : IEntityTypeConfiguration<SiteFinding>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SiteFinding> builder)
    {
        builder.ToTable("SiteFindings");
        builder.HasKey(finding => finding.Id);

        builder.Property(finding => finding.Code)
            .HasMaxLength(SiteIntelligenceLimits.MaxFindingCodeLength)
            .IsRequired();
        builder.Property(finding => finding.Severity)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();
        builder.Property(finding => finding.Url)
            .HasMaxLength(SiteIntelligenceLimits.MaxUrlLength);
        builder.Property(finding => finding.Evidence)
            .HasMaxLength(SiteIntelligenceLimits.MaxEvidenceLength)
            .IsRequired();
        builder.Property(finding => finding.Recommendation)
            .HasMaxLength(SiteIntelligenceLimits.MaxRecommendationLength)
            .IsRequired();

        builder.Property<Guid>("SiteReportId");
        builder.HasIndex("SiteReportId");
    }
}
