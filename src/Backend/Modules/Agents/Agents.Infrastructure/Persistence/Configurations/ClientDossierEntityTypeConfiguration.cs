using System.Text.Json;
using System.Text.Json.Serialization;
using Agents.Domain.Dossiers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agents.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF Core de <see cref="ClientDossier"/> no schema agents.
/// </summary>
public sealed class ClientDossierEntityTypeConfiguration : IEntityTypeConfiguration<ClientDossier>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ClientDossier> builder)
    {
        builder.ToTable("ClientDossiers");
        builder.HasKey(dossier => dossier.Id);
        builder.Ignore(dossier => dossier.DomainEvents);

        builder.Property(dossier => dossier.WorkspaceId).IsRequired();
        builder.Property(dossier => dossier.SiteUrl)
            .HasMaxLength(DossierLimits.MaxSiteUrlLength)
            .IsRequired();
        builder.Property(dossier => dossier.Offer)
            .HasMaxLength(DossierLimits.MaxOfferLength)
            .IsRequired();
        builder.Property(dossier => dossier.Icp)
            .HasMaxLength(DossierLimits.MaxIcpLength)
            .IsRequired();
        builder.Property(dossier => dossier.MonthlyMediaBudget)
            .HasPrecision(18, 2)
            .IsRequired();
        builder.Property(dossier => dossier.Version).IsRequired();
        builder.Property(dossier => dossier.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property<List<AcquisitionChannel>>("_channels")
            .HasField("_channels")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnName("ChannelsJson")
            .HasConversion(
                channels => JsonSerializer.Serialize(channels, JsonOptions),
                json => JsonSerializer.Deserialize<List<AcquisitionChannel>>(json, JsonOptions) ?? new List<AcquisitionChannel>())
            .IsRequired();
        builder.Ignore(dossier => dossier.Channels);

        builder.Property<List<string>>("_destinationHostAllowlist")
            .HasField("_destinationHostAllowlist")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnName("DestinationHostAllowlistJson")
            .HasConversion(
                hosts => JsonSerializer.Serialize(hosts, JsonOptions),
                json => JsonSerializer.Deserialize<List<string>>(json, JsonOptions) ?? new List<string>())
            .IsRequired();
        builder.Ignore(dossier => dossier.DestinationHostAllowlist);

        builder.OwnsOne(dossier => dossier.Market, market =>
        {
            market.Property(item => item.Country)
                .HasColumnName("Country")
                .HasMaxLength(DossierLimits.MaxMarketTextLength)
                .IsRequired();
            market.Property(item => item.City)
                .HasColumnName("City")
                .HasMaxLength(DossierLimits.MaxMarketTextLength);
        });

        builder.OwnsOne(dossier => dossier.Restrictions, restrictions =>
        {
            restrictions.Property<List<string>>("_forbiddenTerms")
                .HasField("_forbiddenTerms")
                .UsePropertyAccessMode(PropertyAccessMode.Field)
                .HasColumnName("ForbiddenTermsJson")
                .HasConversion(
                    values => JsonSerializer.Serialize(values, JsonOptions),
                    json => JsonSerializer.Deserialize<List<string>>(json, JsonOptions) ?? new List<string>())
                .IsRequired();
            restrictions.Property<List<string>>("_competitors")
                .HasField("_competitors")
                .UsePropertyAccessMode(PropertyAccessMode.Field)
                .HasColumnName("CompetitorsJson")
                .HasConversion(
                    values => JsonSerializer.Serialize(values, JsonOptions),
                    json => JsonSerializer.Deserialize<List<string>>(json, JsonOptions) ?? new List<string>())
                .IsRequired();
            restrictions.Property<List<string>>("_disallowedClaims")
                .HasField("_disallowedClaims")
                .UsePropertyAccessMode(PropertyAccessMode.Field)
                .HasColumnName("DisallowedClaimsJson")
                .HasConversion(
                    values => JsonSerializer.Serialize(values, JsonOptions),
                    json => JsonSerializer.Deserialize<List<string>>(json, JsonOptions) ?? new List<string>())
                .IsRequired();

            restrictions.Ignore(item => item.ForbiddenTerms);
            restrictions.Ignore(item => item.Competitors);
            restrictions.Ignore(item => item.DisallowedClaims);
        });

        builder.HasIndex(dossier => new { dossier.WorkspaceId, dossier.Version })
            .IsUnique();
        builder.HasIndex(dossier => dossier.WorkspaceId)
            .IsUnique()
            .HasFilter("[Status] = N'Current'")
            .HasDatabaseName("IX_ClientDossiers_Workspace_Current");
    }
}
