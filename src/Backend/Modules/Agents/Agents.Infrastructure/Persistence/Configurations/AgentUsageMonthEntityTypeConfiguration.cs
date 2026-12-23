using Agents.Domain.Usage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agents.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF Core de <see cref="AgentUsageMonth"/> no schema agents.
/// </summary>
public sealed class AgentUsageMonthEntityTypeConfiguration : IEntityTypeConfiguration<AgentUsageMonth>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AgentUsageMonth> builder)
    {
        builder.ToTable("AgentUsageMonths");
        builder.HasKey(month => month.Id);
        builder.Ignore(month => month.Used);

        builder.Property(month => month.PeriodYear).IsRequired();
        builder.Property(month => month.PeriodMonth).IsRequired();
        builder.Property(month => month.Class)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(month => month.ReservedUnits).IsRequired();
        builder.Property(month => month.ConsumedUnits).IsRequired();
        builder.Property(month => month.RowVersion)
            .IsRowVersion()
            .IsRequired();

        builder.HasIndex(month => new { month.PeriodYear, month.PeriodMonth, month.Class })
            .IsUnique()
            .HasDatabaseName("IX_AgentUsageMonths_Period_Class");
    }
}
