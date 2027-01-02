using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialPublishing.Domain.Ideation;

namespace SocialPublishing.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF Core de <see cref="ContentIdeaPackMaterialization"/>.
/// </summary>
public sealed class ContentIdeaPackMaterializationEntityTypeConfiguration
    : IEntityTypeConfiguration<ContentIdeaPackMaterialization>
{
    private static readonly JsonSerializerOptions JsonOptions = new();

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ContentIdeaPackMaterialization> builder)
    {
        builder.ToTable("ContentIdeaPackMaterializations");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.PackId).IsRequired();
        builder.Property(m => m.WorkspaceId).IsRequired();
        builder.Property(m => m.CreatedAtUtc).IsRequired();
        builder.HasIndex(m => m.PackId).IsUnique();

        builder.Property<List<Guid>>("_createdPostIds")
            .HasField("_createdPostIds")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnName("CreatedPostIdsJson")
            .HasConversion(
                v => JsonSerializer.Serialize(v, JsonOptions),
                v => JsonSerializer.Deserialize<List<Guid>>(v, JsonOptions) ?? new List<Guid>())
            .IsRequired();

        builder.Property<List<ContentIdeaPackFailedIdea>>("_failedIdeas")
            .HasField("_failedIdeas")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnName("FailedIdeasJson")
            .HasConversion(
                v => JsonSerializer.Serialize(v, JsonOptions),
                v => JsonSerializer.Deserialize<List<ContentIdeaPackFailedIdea>>(v, JsonOptions) ?? new List<ContentIdeaPackFailedIdea>())
            .IsRequired();

        builder.Ignore(m => m.CreatedPostIds);
        builder.Ignore(m => m.FailedIdeas);
        builder.Ignore(m => m.HasRetriableFailures);
    }
}
