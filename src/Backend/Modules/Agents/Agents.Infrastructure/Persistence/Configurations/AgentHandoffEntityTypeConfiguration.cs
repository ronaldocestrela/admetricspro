using Agents.Domain.Handoffs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agents.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF Core de <see cref="AgentHandoff"/> no schema agents.
/// </summary>
public sealed class AgentHandoffEntityTypeConfiguration : IEntityTypeConfiguration<AgentHandoff>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AgentHandoff> builder)
    {
        builder.ToTable("AgentHandoffs");
        builder.HasKey(handoff => handoff.Id);
        builder.Ignore(handoff => handoff.DomainEvents);

        builder.Property(handoff => handoff.WorkspaceId).IsRequired();
        builder.Property(handoff => handoff.SourceProposalId).IsRequired();
        builder.Property(handoff => handoff.SourceKind)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(handoff => handoff.DestinationKind)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(handoff => handoff.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(handoff => handoff.CreatedAtUtc).IsRequired();

        builder.HasIndex(handoff => new { handoff.WorkspaceId, handoff.DestinationKind })
            .IsUnique()
            .HasFilter("[Status] = N'Current'")
            .HasDatabaseName("IX_AgentHandoffs_Workspace_Destination_Current");
    }
}
