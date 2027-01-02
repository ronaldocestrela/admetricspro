using Agents.Domain.Paid;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agents.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF Core de <see cref="PaidAutonomyPolicy"/> no schema agents.
/// </summary>
public sealed class PaidAutonomyPolicyEntityTypeConfiguration : IEntityTypeConfiguration<PaidAutonomyPolicy>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<PaidAutonomyPolicy> builder)
    {
        builder.ToTable("PaidAutonomyPolicies");
        builder.HasKey(policy => policy.Id);
        builder.Ignore(policy => policy.DomainEvents);

        builder.Property(policy => policy.WorkspaceId).IsRequired();
        builder.Property(policy => policy.Mode)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(policy => policy.BudgetFloorPercent)
            .HasPrecision(5, 2)
            .IsRequired();

        builder.HasIndex(policy => policy.WorkspaceId)
            .IsUnique()
            .HasDatabaseName("IX_PaidAutonomyPolicies_Workspace");
    }
}
