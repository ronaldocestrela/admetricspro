using System.Text.Json;
using System.Text.Json.Nodes;
using Agents.Domain.Dossiers;

namespace Agents.Application.Strategy;

/// <summary>
/// Copia para o JSON do modelo as lacunas, a entrada versionada e os termos proibidos do pacote.
/// O modelo não escolhe esses campos.
/// </summary>
public static class StrategyDocumentStamper
{
    /// <summary>
    /// Sobrescreve <c>gaps</c>, <c>input</c> e <c>forbiddenTermsSnapshot</c> com o pacote.
    /// JSON inválido volta inalterado para o gate recusar.
    /// </summary>
    /// <param name="payloadJson">JSON candidato do modelo.</param>
    /// <param name="package">Pacote da corrida.</param>
    /// <returns>JSON carimbado ou o original.</returns>
    public static string Stamp(string payloadJson, StrategyInputPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return payloadJson;
        }

        JsonNode? node;
        try
        {
            node = JsonNode.Parse(payloadJson);
        }
        catch (JsonException)
        {
            return payloadJson;
        }

        if (node is not JsonObject root)
        {
            return payloadJson;
        }

        root["schema"] = "agents.strategy.v1";
        root["gaps"] = new JsonArray(package.Gaps.Select(gap => JsonValue.Create(gap)).ToArray());
        root["forbiddenTermsSnapshot"] = new JsonArray(
            CollectForbidden(package).Select(term => JsonValue.Create(term)).ToArray());
        root["input"] = BuildInput(package);
        StampConnections(root, package);
        return root.ToJsonString();
    }

    private static JsonObject BuildInput(StrategyInputPackage package)
    {
        var connected = ConnectedChannels(package);
        return new JsonObject
        {
            ["dossierId"] = package.Dossier.Id.ToString("D"),
            ["dossierVersion"] = package.Dossier.Version,
            ["monthlyMediaBudget"] = package.Dossier.MonthlyMediaBudget,
            ["channels"] = new JsonArray(package.Dossier.Channels.Select(channel => JsonValue.Create(channel.ToString())).ToArray()),
            ["offer"] = package.Dossier.Offer,
            ["icp"] = package.Dossier.Icp,
            ["market"] = new JsonObject
            {
                ["country"] = package.Dossier.Country,
                ["city"] = package.Dossier.City,
            },
            ["seoReportId"] = package.Seo?.ReportId.ToString("D"),
            ["geoReportId"] = package.Geo?.ReportId.ToString("D"),
            ["paidMetricsPresent"] = package.PaidMetrics is not null,
            ["socialMetricsPresent"] = package.SocialMetrics is not null,
            ["connectedChannels"] = new JsonArray(connected.Select(channel => JsonValue.Create(channel)).ToArray()),
        };
    }

    private static void StampConnections(JsonObject root, StrategyInputPackage package)
    {
        if (root["channelMix"] is not JsonArray mix)
        {
            return;
        }

        var connected = new HashSet<string>(ConnectedChannels(package), StringComparer.Ordinal);
        foreach (var item in mix.OfType<JsonObject>())
        {
            var channel = item["channel"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(channel))
            {
                continue;
            }

            item["connected"] = connected.Contains(channel);
        }
    }

    private static IReadOnlyList<string> ConnectedChannels(StrategyInputPackage package)
    {
        var connected = new List<string>();
        if (package.Connections?.HasOrganicConnection == true)
        {
            connected.AddRange(package.Dossier.Channels
                .Where(channel => channel is AcquisitionChannel.OrganicInstagram
                    or AcquisitionChannel.OrganicFacebook
                    or AcquisitionChannel.OrganicTikTok)
                .Select(channel => channel.ToString()));
        }

        if (package.Connections?.HasPaidAccount == true)
        {
            foreach (var platform in package.Connections.PaidPlatforms)
            {
                var mapped = platform.Equals("BingAds", StringComparison.OrdinalIgnoreCase)
                    ? nameof(AcquisitionChannel.MicrosoftAds)
                    : platform;
                connected.Add(mapped);
            }
        }

        return connected.Distinct(StringComparer.Ordinal).ToList();
    }

    private static IReadOnlyList<string> CollectForbidden(StrategyInputPackage package)
    {
        var terms = new List<string>();
        terms.AddRange(package.Dossier.ForbiddenTerms);
        terms.AddRange(package.Dossier.DisallowedClaims);
        if (package.BrandVoice is not null)
        {
            terms.AddRange(package.BrandVoice.ForbiddenTerms);
        }

        return terms
            .Where(term => !string.IsNullOrWhiteSpace(term))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
