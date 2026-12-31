using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialPublishing.Domain.Ideation;

namespace SocialPublishing.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF Core de <see cref="ContentIdeaPack"/> e <see cref="ContentIdea"/>.
/// </summary>
public sealed class ContentIdeaPackEntityTypeConfiguration : IEntityTypeConfiguration<ContentIdeaPack>
{
    private static readonly JsonSerializerOptions JsonOptions = new();

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ContentIdeaPack> builder)
    {
        builder.ToTable("ContentIdeaPacks");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.WorkspaceId).IsRequired();
        builder.Property(p => p.GenerationId).IsRequired();
        builder.Property(p => p.RunId).IsRequired();
        builder.Property(p => p.StrategyProposalId).IsRequired();
        builder.Property(p => p.RangeStart).IsRequired();
        builder.Property(p => p.RangeEnd).IsRequired();
        builder.Property(p => p.TimeZoneId).HasMaxLength(64).IsRequired();
        builder.Property(p => p.PostsPerWeek).IsRequired();
        builder.Property(p => p.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(p => p.CreatedAtUtc).IsRequired();
        builder.Property(p => p.ClientApprovalComment).HasMaxLength(2000);
        builder.HasIndex(p => p.WorkspaceId);
        builder.HasIndex(p => p.RunId).IsUnique();

        builder.Ignore(p => p.Ideas);
        builder.Ignore(p => p.ActiveIdeas);
        builder.HasMany<ContentIdea>("_ideas")
            .WithOne()
            .HasForeignKey(i => i.PackId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation("_ideas")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>
/// Mapeamento EF Core de <see cref="ContentIdea"/>.
/// </summary>
public sealed class ContentIdeaEntityTypeConfiguration : IEntityTypeConfiguration<ContentIdea>
{
    private static readonly JsonSerializerOptions JsonOptions = new();

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ContentIdea> builder)
    {
        builder.ToTable("ContentIdeas");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.PackId).IsRequired();
        builder.Property(i => i.LocalDate).IsRequired();
        builder.Property(i => i.Platform).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(i => i.Format).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(i => i.Pillar).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(i => i.Hook).HasMaxLength(280).IsRequired();
        builder.Property(i => i.Angle).HasMaxLength(280).IsRequired();
        builder.Property(i => i.Cta).HasMaxLength(280).IsRequired();
        builder.Property(i => i.StrategyProposalId).IsRequired();
        builder.Property(i => i.StrategyCitation).HasMaxLength(64).IsRequired();
        builder.Property(i => i.VisualDirection).HasMaxLength(500);
        builder.Property(i => i.Dropped).IsRequired();

        builder.Property<List<ContentIdeaScene>>("_scenes")
            .HasField("_scenes")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnName("ScenesJson")
            .HasConversion(
                v => JsonSerializer.Serialize(v, JsonOptions),
                v => JsonSerializer.Deserialize<List<ContentIdeaScene>>(v, JsonOptions) ?? new List<ContentIdeaScene>())
            .IsRequired();

        builder.Property<List<ContentIdeaSlide>>("_slides")
            .HasField("_slides")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnName("SlidesJson")
            .HasConversion(
                v => JsonSerializer.Serialize(v, JsonOptions),
                v => JsonSerializer.Deserialize<List<ContentIdeaSlide>>(v, JsonOptions) ?? new List<ContentIdeaSlide>())
            .IsRequired();

        builder.Ignore(i => i.Scenes);
        builder.Ignore(i => i.Slides);
        builder.HasIndex(i => i.PackId);
    }
}
