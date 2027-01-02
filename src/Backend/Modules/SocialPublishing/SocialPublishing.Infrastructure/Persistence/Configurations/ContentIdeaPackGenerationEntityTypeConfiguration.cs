using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialPublishing.Domain.Ideation;

namespace SocialPublishing.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF Core de <see cref="ContentIdeaPackGeneration"/>.
/// </summary>
public sealed class ContentIdeaPackGenerationEntityTypeConfiguration : IEntityTypeConfiguration<ContentIdeaPackGeneration>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ContentIdeaPackGeneration> builder)
    {
        builder.ToTable("ContentIdeaPackGenerations");
        builder.HasKey(g => g.Id);
        builder.Property(g => g.WorkspaceId).IsRequired();
        builder.Property(g => g.RangeStart).IsRequired();
        builder.Property(g => g.RangeEnd).IsRequired();
        builder.Property(g => g.TimeZoneId).HasMaxLength(64).IsRequired();
        builder.Property(g => g.PostsPerWeek).IsRequired();
        builder.Property(g => g.StrategyProposalId).IsRequired();
        builder.Property(g => g.RunId);
        builder.Property(g => g.PackId);
        builder.Property(g => g.CreatedAtUtc).IsRequired();
        builder.HasIndex(g => g.WorkspaceId);
        builder.HasIndex(g => g.RunId);
    }
}
