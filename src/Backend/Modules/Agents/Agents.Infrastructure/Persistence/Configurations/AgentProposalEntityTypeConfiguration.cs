using Agents.Domain.Proposals;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agents.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF Core de <see cref="AgentProposal"/> no schema agents.
/// </summary>
public sealed class AgentProposalEntityTypeConfiguration : IEntityTypeConfiguration<AgentProposal>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AgentProposal> builder)
    {
        builder.ToTable("AgentProposals");
        builder.HasKey(proposal => proposal.Id);
        builder.Ignore(proposal => proposal.DomainEvents);

        builder.Property(proposal => proposal.WorkspaceId).IsRequired();
        builder.Property(proposal => proposal.Kind)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(proposal => proposal.RunId).IsRequired();
        builder.Property(proposal => proposal.PayloadJson).IsRequired();
        builder.Property(proposal => proposal.Version).IsRequired();
        builder.Property(proposal => proposal.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.HasOne(proposal => proposal.Decision)
            .WithOne()
            .HasForeignKey<ApprovalDecision>(decision => decision.ProposalId);

        builder.HasIndex(proposal => new { proposal.WorkspaceId, proposal.Kind })
            .IsUnique()
            .HasFilter("[Status] = N'Approved'")
            .HasDatabaseName("IX_AgentProposals_Workspace_Kind_Approved");
    }
}
