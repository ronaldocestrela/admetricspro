using System.Text.Json;
using System.Text.Json.Serialization;
using Agents.Domain.Dossiers;

namespace Agents.Application.Dossiers.DTOs;

/// <summary>
/// Revisão vigente do dossiê do cliente exposta pela API.
/// </summary>
/// <param name="Id">Identificador desta revisão.</param>
/// <param name="WorkspaceId">Workspace dono do briefing.</param>
/// <param name="Version">Número da versão. A primeira é 1.</param>
/// <param name="Status">Situação da revisão. A leitura HTTP devolve a vigente.</param>
/// <param name="SiteUrl">URL absoluta https do site.</param>
/// <param name="Offer">Oferta do cliente.</param>
/// <param name="Icp">ICP do cliente.</param>
/// <param name="MonthlyMediaBudget">Orçamento mensal de mídia. Zero é válido.</param>
/// <param name="Channels">Canais autorizados, na ordem informada.</param>
/// <param name="Market">Praça do cliente.</param>
/// <param name="Restrictions">Restrições extras do briefing.</param>
/// <param name="DestinationHostAllowlist">Hosts extras aceitos na URL de destino do plano pago.</param>
public sealed record ClientDossierDto(
    Guid Id,
    Guid WorkspaceId,
    int Version,
    [property: JsonConverter(typeof(ClientDossierDto.StatusJsonConverter))]
    DossierStatus Status,
    string SiteUrl,
    string Offer,
    string Icp,
    decimal MonthlyMediaBudget,
    [property: JsonConverter(typeof(ClientDossierDto.ChannelListJsonConverter))]
    IReadOnlyList<AcquisitionChannel> Channels,
    DossierMarketDto Market,
    DossierRestrictionsDto Restrictions,
    IReadOnlyList<string> DestinationHostAllowlist)
{
    /// <summary>
    /// Projeta o agregado de domínio para o contrato da API.
    /// </summary>
    /// <param name="dossier">Revisão a projetar.</param>
    /// <returns>DTO com cópia das listas, sem compartilhar o estado mutável do agregado.</returns>
    public static ClientDossierDto From(ClientDossier dossier)
    {
        ArgumentNullException.ThrowIfNull(dossier);

        return new ClientDossierDto(
            dossier.Id,
            dossier.WorkspaceId,
            dossier.Version,
            dossier.Status,
            dossier.SiteUrl,
            dossier.Offer,
            dossier.Icp,
            dossier.MonthlyMediaBudget,
            dossier.Channels.ToArray(),
            new DossierMarketDto(dossier.Market.Country, dossier.Market.City),
            new DossierRestrictionsDto(
                dossier.Restrictions.ForbiddenTerms.ToArray(),
                dossier.Restrictions.Competitors.ToArray(),
                dossier.Restrictions.DisallowedClaims.ToArray()),
            dossier.DestinationHostAllowlist.ToArray());
    }

    /// <summary>
    /// Serializa <see cref="DossierStatus"/> pelo nome do enum.
    /// </summary>
    public sealed class StatusJsonConverter : JsonConverter<DossierStatus>
    {
        /// <inheritdoc />
        public override DossierStatus Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String
                && Enum.TryParse<DossierStatus>(reader.GetString(), ignoreCase: false, out var status)
                && Enum.IsDefined(status))
            {
                return status;
            }

            throw new JsonException("Status de dossiê fora do contrato.");
        }

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, DossierStatus value, JsonSerializerOptions options)
        {
            ArgumentNullException.ThrowIfNull(writer);
            writer.WriteStringValue(value.ToString());
        }
    }

    /// <summary>
    /// Serializa a lista de canais pelos nomes do enum <see cref="AcquisitionChannel"/>.
    /// </summary>
    public sealed class ChannelListJsonConverter : JsonConverter<IReadOnlyList<AcquisitionChannel>>
    {
        /// <inheritdoc />
        public override IReadOnlyList<AcquisitionChannel> Read(
            ref Utf8JsonReader reader,
            Type typeToConvert,
            JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartArray)
            {
                throw new JsonException("A lista de canais está fora do contrato.");
            }

            var channels = new List<AcquisitionChannel>();
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                if (reader.TokenType != JsonTokenType.String
                    || !Enum.TryParse<AcquisitionChannel>(reader.GetString(), ignoreCase: false, out var channel)
                    || !Enum.IsDefined(channel))
                {
                    throw new JsonException("Canal de aquisição fora do contrato.");
                }

                channels.Add(channel);
            }

            return channels;
        }

        /// <inheritdoc />
        public override void Write(
            Utf8JsonWriter writer,
            IReadOnlyList<AcquisitionChannel> value,
            JsonSerializerOptions options)
        {
            ArgumentNullException.ThrowIfNull(writer);
            writer.WriteStartArray();
            foreach (var channel in value)
            {
                writer.WriteStringValue(channel.ToString());
            }

            writer.WriteEndArray();
        }
    }
}
