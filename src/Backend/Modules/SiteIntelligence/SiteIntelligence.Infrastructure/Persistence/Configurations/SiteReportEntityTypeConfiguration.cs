using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF Core de <see cref="SiteReport"/> e achados filhos no schema siteintel.
/// </summary>
public sealed class SiteReportEntityTypeConfiguration : IEntityTypeConfiguration<SiteReport>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SiteReport> builder)
    {
        builder.ToTable("SiteReports");
        builder.HasKey(report => report.Id);
        builder.Ignore(report => report.DomainEvents);

        builder.Property(report => report.WorkspaceId).IsRequired();
        builder.Property(report => report.Kind)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();
        builder.Property(report => report.RunId);
        builder.Property(report => report.Status)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();
        builder.Property(report => report.PagesCrawled).IsRequired();
        builder.Property(report => report.CrawlRan).IsRequired();
        builder.Property(report => report.CreatedAtUtc).IsRequired();
        builder.Property(report => report.SpeedStatus)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();
        builder.Property(report => report.SpeedReason)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(report => report.LcpMilliseconds);
        builder.Property(report => report.InpMilliseconds);
        builder.Property(report => report.Cls);
        builder.Property(report => report.Summary)
            .HasMaxLength(SiteIntelligenceLimits.MaxSummaryLength);
        builder.Property(report => report.SynthesisLanguageTokens).IsRequired();
        builder.Property(report => report.PdfObjectKey)
            .HasMaxLength(SiteIntelligenceLimits.MaxPdfObjectKeyLength);
        var warnings = builder.Property<List<string>>("_warnings")
            .HasColumnName("WarningsJson")
            .HasField("_warnings")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasConversion(
                value => JsonSerializer.Serialize(value, (JsonSerializerOptions?)null),
                value => JsonSerializer.Deserialize<List<string>>(value, (JsonSerializerOptions?)null) ?? new List<string>());
        warnings.Metadata.SetValueComparer(new ValueComparer<List<string>>(
            (left, right) => (left ?? new List<string>()).SequenceEqual(right ?? new List<string>()),
            value => value.Aggregate(0, (hash, item) => HashCode.Combine(hash, item.GetHashCode(StringComparison.Ordinal))),
            value => value.ToList()));

        builder.HasIndex(report => new { report.WorkspaceId, report.Kind });
        builder.HasIndex(report => report.RunId)
            .IsUnique()
            .HasFilter("[RunId] IS NOT NULL")
            .HasDatabaseName("IX_SiteReports_RunId");

        builder.HasMany(report => report.Findings)
            .WithOne()
            .HasForeignKey("SiteReportId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(report => report.Findings)
            .HasField("_findings")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(report => report.Actions)
            .WithOne()
            .HasForeignKey("SiteReportId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(report => report.Actions)
            .HasField("_actions")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(report => report.Warnings);
    }
}
