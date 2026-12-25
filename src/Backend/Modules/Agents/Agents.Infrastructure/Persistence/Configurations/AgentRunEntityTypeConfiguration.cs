using Agents.Domain.Runs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agents.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF Core de <see cref="AgentRun"/> no schema agents.
/// </summary>
public sealed class AgentRunEntityTypeConfiguration : IEntityTypeConfiguration<AgentRun>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AgentRun> builder)
    {
        builder.ToTable("AgentRuns");
        builder.HasKey(run => run.Id);
        builder.Ignore(run => run.DomainEvents);

        builder.Property(run => run.WorkspaceId).IsRequired();
        builder.Property(run => run.Kind)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(run => run.IdempotencyKey).HasMaxLength(256).IsRequired();
        builder.Property(run => run.CorrelationId).IsRequired();
        builder.Property(run => run.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(run => run.Attempt).IsRequired();
        builder.Property(run => run.FailureCode).HasMaxLength(128);
        builder.Property(run => run.FailureDescription).HasMaxLength(1024);
        builder.Property(run => run.QueuedAtUtc).IsRequired();

        builder.HasIndex(run => new { run.WorkspaceId, run.Kind, run.IdempotencyKey });
        builder.HasIndex(run => new { run.WorkspaceId, run.Kind, run.IdempotencyKey })
            .IsUnique()
            .HasFilter("[Status] IN (N'Queued', N'Running')")
            .HasDatabaseName("IX_AgentRuns_Workspace_Kind_Key_Active");
    }
}
