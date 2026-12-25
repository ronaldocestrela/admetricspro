using Agents.Domain.Proposals;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agents.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF Core de <see cref="ApprovalDecision"/> no schema agents.
/// </summary>
public sealed class ApprovalDecisionEntityTypeConfiguration : IEntityTypeConfiguration<ApprovalDecision>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ApprovalDecision> builder)
    {
        builder.ToTable("ApprovalDecisions");
        builder.HasKey(decision => decision.Id);

        builder.Property(decision => decision.ProposalId).IsRequired();
        builder.Property(decision => decision.DecidedByUserId).IsRequired();
        builder.Property(decision => decision.DecidedAtUtc).IsRequired();
        builder.Property(decision => decision.Comment).HasMaxLength(2000);

        builder.HasIndex(decision => decision.ProposalId).IsUnique();
    }
}
