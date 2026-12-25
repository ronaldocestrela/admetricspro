using Agents.Domain.Usage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agents.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF Core de <see cref="AgentUsageReservation"/> no schema agents.
/// </summary>
public sealed class AgentUsageReservationEntityTypeConfiguration : IEntityTypeConfiguration<AgentUsageReservation>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AgentUsageReservation> builder)
    {
        builder.ToTable("AgentUsageReservations");
        builder.HasKey(reservation => reservation.Id);

        builder.Property(reservation => reservation.RunId).IsRequired();
        builder.Property(reservation => reservation.Class)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(reservation => reservation.ReservedUnits).IsRequired();
        builder.Property(reservation => reservation.SettledUnits).IsRequired();
        builder.Property(reservation => reservation.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(reservation => reservation.PeriodYear).IsRequired();
        builder.Property(reservation => reservation.PeriodMonth).IsRequired();

        builder.HasIndex(reservation => new { reservation.RunId, reservation.Class })
            .IsUnique()
            .HasDatabaseName("IX_AgentUsageReservations_Run_Class");
    }
}
