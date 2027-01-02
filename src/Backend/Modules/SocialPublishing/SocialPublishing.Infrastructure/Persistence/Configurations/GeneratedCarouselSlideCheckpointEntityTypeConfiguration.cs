using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF Core de <see cref="GeneratedCarouselSlideCheckpoint"/>.
/// </summary>
public sealed class GeneratedCarouselSlideCheckpointEntityTypeConfiguration
    : IEntityTypeConfiguration<GeneratedCarouselSlideCheckpoint>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<GeneratedCarouselSlideCheckpoint> builder)
    {
        builder.ToTable("GeneratedCarouselSlideCheckpoints");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.PostId).IsRequired();
        builder.Property(c => c.SlideIndex).IsRequired();
        builder.Property(c => c.AssetId).IsRequired();
        builder.Property(c => c.ObjectKey).HasMaxLength(512).IsRequired();
        builder.Property(c => c.MimeType).HasMaxLength(64).IsRequired();
        builder.Property(c => c.Width).IsRequired();
        builder.Property(c => c.Height).IsRequired();
        builder.Property(c => c.CreatedAtUtc).IsRequired();
        builder.HasIndex(c => new { c.PostId, c.SlideIndex }).IsUnique();
    }
}
