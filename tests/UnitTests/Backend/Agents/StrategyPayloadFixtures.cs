using Agents.Domain.Dossiers;
using Agents.Domain.Strategy;

namespace UnitTests.Backend.Agents;

/// <summary>
/// JSON mínimo válido de <c>agents.strategy.v1</c> para testes de handoff e da vigente.
/// </summary>
internal static class StrategyPayloadFixtures
{
    /// <summary>
    /// Monta um documento aceito por <see cref="DigitalStrategyDocument.Create"/> com o mix informado.
    /// </summary>
    /// <param name="mixItems">Itens JSON de <c>channelMix</c>, já serializados.</param>
    /// <returns>JSON do schema da estratégia.</returns>
    public static string Document(params string[] mixItems)
    {
        var mix = mixItems.Length == 0
            ? """{ "channel": "OrganicInstagram", "role": "Organic", "connected": true, "active": true }"""
            : string.Join(",\n            ", mixItems);

        return $$"""
        {
          "schema": "agents.strategy.v1",
          "positioning": "Consultoria próxima para agências que precisam de previsibilidade.",
          "offer": "Consultoria de tráfego pago",
          "icp": "Agências de médio porte no Brasil",
          "market": { "country": "Brasil", "city": "São Paulo" },
          "funnel": {
            "attract": { "action": "Publicar prova orgânica semanal" },
            "capture": { "action": "Oferecer diagnóstico na página" },
            "convert": { "action": "Agendar conversa comercial" }
          },
          "channelMix": [
            {{mix}}
          ],
          "paidReserve": null,
          "messages": {
            "attract": "Mostre o método com prova e recorte de praça.",
            "capture": "Convide para o diagnóstico.",
            "convert": "Feche a conversa com o próximo passo."
          },
          "kpis": [
            { "name": "Leads", "baseline": null, "target": 40 },
            { "name": "CPA", "baseline": null, "target": 80 }
          ],
          "plan": {
            "d30": [ { "action": "Alinhar oferta e página", "owner": "Agency" } ],
            "d60": [ { "action": "Ligar a conta Meta", "owner": "Client" } ],
            "d90": [ { "action": "Revisar mix e hipóteses", "owner": "Agency" } ]
          },
          "hypotheses": [
            { "statement": "Criativo de prova reduz CPA", "channel": "MetaAds", "stopCriterion": "CPA acima de 120 por 7 dias" }
          ],
          "gaps": [ "brandVoice" ],
          "input": {
            "dossierId": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910",
            "dossierVersion": 1,
            "monthlyMediaBudget": 5000,
            "channels": [ "OrganicInstagram", "MetaAds" ],
            "offer": "Consultoria de tráfego pago",
            "icp": "Agências de médio porte no Brasil",
            "market": { "country": "Brasil", "city": "São Paulo" },
            "seoReportId": null,
            "geoReportId": null,
            "paidMetricsPresent": false,
            "socialMetricsPresent": false,
            "connectedChannels": [ "OrganicInstagram" ]
          },
          "forbiddenTermsSnapshot": [ "garantido", "milagre" ]
        }
        """;
    }

    /// <summary>
    /// Item de mix com papel e fatia paga quando o papel é pago.
    /// </summary>
    /// <param name="channel">Nome de <see cref="AcquisitionChannel"/>.</param>
    /// <param name="role">Organic, Paid ou Both.</param>
    /// <param name="paidSharePercent">Fatia paga, ou nulo.</param>
    /// <returns>Objeto JSON do item.</returns>
    public static string MixItem(string channel, string role, decimal? paidSharePercent = null)
    {
        var share = paidSharePercent is { } value
            ? $""", "paidSharePercent": {value.ToString(System.Globalization.CultureInfo.InvariantCulture)}"""
            : string.Empty;
        return $$"""{ "channel": "{{channel}}", "role": "{{role}}", "connected": true, "active": true{{share}} }""";
    }

    /// <summary>
    /// Documento padrão: Instagram orgânico e Meta Ads pago a 100%.
    /// </summary>
    public static string OrganicInstagramAndPaidMeta() =>
        Document(
            MixItem("OrganicInstagram", "Organic"),
            MixItem("MetaAds", "Paid", 100));

    /// <summary>
    /// Documento com Meta Ads só orgânico no mix.
    /// </summary>
    public static string OrganicInstagramAndOrganicMeta() =>
        Document(
            MixItem("OrganicInstagram", "Organic"),
            MixItem("MetaAds", "Organic"));

    /// <summary>
    /// Documento com Meta Ads em papel Both.
    /// </summary>
    public static string OrganicInstagramAndBothMeta() =>
        Document(
            MixItem("OrganicInstagram", "Organic"),
            MixItem("MetaAds", "Both", 100));

    /// <summary>
    /// Documento só com o canal pago informado em papel Paid.
    /// </summary>
    /// <param name="channel">Canal Ads.</param>
    public static string PaidOnly(AcquisitionChannel channel) =>
        Document(MixItem(channel.ToString(), "Paid", 100));

    /// <summary>
    /// Documento só com Instagram orgânico.
    /// </summary>
    public static string OrganicOnly() =>
        Document(MixItem("OrganicInstagram", "Organic"));
}
