using Agents.Domain.Dossiers;
using Agents.Domain.Paid;

namespace UnitTests.Backend.Agents;

/// <summary>
/// JSON canônico de <c>agents.paid-plan.v1</c> para os testes do contrato e da aprovação de verba.
/// </summary>
public static class PaidPlanPayloadFixtures
{
    /// <summary>
    /// Identificador estável da estratégia citada pelo plano.
    /// </summary>
    public static readonly Guid StrategyProposalId = Guid.Parse("bbbbbbbb-cccc-dddd-eeee-ffffffffffff");

    /// <summary>
    /// Identificador estável da campanha pronta para subir.
    /// </summary>
    public static readonly Guid ReadyCampaignId = Guid.Parse("11111111-aaaa-bbbb-cccc-ddddeeee0001");

    /// <summary>
    /// Identificador estável da campanha só de recomendação.
    /// </summary>
    public static readonly Guid RecommendationCampaignId = Guid.Parse("11111111-aaaa-bbbb-cccc-ddddeeee0002");

    /// <summary>
    /// Identificador estável do conjunto.
    /// </summary>
    public static readonly Guid AdSetId = Guid.Parse("22222222-aaaa-bbbb-cccc-ddddeeee0001");

    /// <summary>
    /// Identificador estável do conjunto só de recomendação.
    /// </summary>
    public static readonly Guid RecommendationAdSetId = Guid.Parse("22222222-aaaa-bbbb-cccc-ddddeeee0002");

    /// <summary>
    /// Identificador estável do anúncio.
    /// </summary>
    public static readonly Guid AdId = Guid.Parse("33333333-aaaa-bbbb-cccc-ddddeeee0001");

    /// <summary>
    /// Identificador estável do anúncio só de recomendação.
    /// </summary>
    public static readonly Guid RecommendationAdId = Guid.Parse("33333333-aaaa-bbbb-cccc-ddddeeee0002");

    /// <summary>
    /// Identificador estável do post orgânico citado como criativo.
    /// </summary>
    public static readonly Guid OrganicPostId = Guid.Parse("44444444-aaaa-bbbb-cccc-ddddeeee0001");

    /// <summary>
    /// Identificador estável do ativo do Creative Hub.
    /// </summary>
    public static readonly Guid CreativeHubAssetId = Guid.Parse("55555555-aaaa-bbbb-cccc-ddddeeee0001");

    /// <summary>
    /// Plano Meta válido, conta conectada, um item pronto e um só de recomendação.
    /// </summary>
    /// <param name="dailyBudget">Orçamento diário da campanha pronta.</param>
    /// <param name="currency">Moeda do plano.</param>
    /// <param name="campaignName">Nome da campanha pronta.</param>
    /// <param name="destinationUrl">URL de destino do anúncio.</param>
    /// <param name="country">País do público.</param>
    /// <param name="city">Cidade do público.</param>
    /// <param name="radiusKm">Raio em km, ou nulo.</param>
    /// <param name="interests">Interesses do conjunto.</param>
    /// <param name="creativeKind">Origem do criativo.</param>
    /// <param name="creativeId">Identificador do criativo.</param>
    /// <param name="connected">Se a conta da rede está conectada.</param>
    /// <param name="includeRecommendation">Se inclui item <c>RecommendationOnly</c>.</param>
    /// <param name="strategyProposalId">Estratégia citada. Nulo usa o id estável.</param>
    /// <returns>JSON do plano.</returns>
    public static string ValidMeta(
        decimal dailyBudget = 50m,
        string currency = "BRL",
        string campaignName = "Leads São Paulo",
        string destinationUrl = "https://cliente.example/oferta",
        string country = "Brasil",
        string? city = "São Paulo",
        decimal? radiusKm = null,
        IReadOnlyList<string>? interests = null,
        string creativeKind = "OrganicPost",
        Guid? creativeId = null,
        bool connected = true,
        bool includeRecommendation = true,
        Guid? strategyProposalId = null)
    {
        interests ??= ["marketing digital"];
        var interestJson = string.Join(",", interests.Select(item => $"\"{item}\""));
        var radiusJson = radiusKm is null ? "null" : radiusKm.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var cityJson = city is null ? "null" : $"\"{city}\"";
        var creative = creativeId ?? (creativeKind == "CreativeHub" ? CreativeHubAssetId : OrganicPostId);
        var recommendation = includeRecommendation
            ? $$"""
              ,{
                "id": "{{RecommendationCampaignId}}",
                "name": "Remarketing só recomendado",
                "status": "RecommendationOnly",
                "dailyBudget": 20,
                "adSets": [
                  {
                    "id": "{{RecommendationAdSetId}}",
                    "name": "Conjunto recomendado",
                    "ageMin": 25,
                    "ageMax": 54,
                    "country": "{{country}}",
                    "city": {{cityJson}},
                    "radiusKm": {{radiusJson}},
                    "interests": [{{interestJson}}],
                    "ads": [
                      {
                        "id": "{{RecommendationAdId}}",
                        "name": "Anúncio recomendado",
                        "destinationUrl": "{{destinationUrl}}",
                        "creative": { "kind": "{{creativeKind}}", "id": "{{creative}}" }
                      }
                    ]
                  }
                ]
              }
              """
            : string.Empty;

        return $$"""
            {
              "schema": "{{PaidMediaPlan.Schema}}",
              "strategyProposalId": "{{strategyProposalId ?? StrategyProposalId}}",
              "network": "{{AcquisitionChannel.MetaAds}}",
              "objective": "{{PaidCampaignObjective.Leads}}",
              "currency": "{{currency}}",
              "connected": {{(connected ? "true" : "false")}},
              "campaigns": [
                {
                  "id": "{{ReadyCampaignId}}",
                  "name": "{{campaignName}}",
                  "status": "ReadyToLaunch",
                  "dailyBudget": {{dailyBudget.ToString(System.Globalization.CultureInfo.InvariantCulture)}},
                  "adSets": [
                    {
                      "id": "{{AdSetId}}",
                      "name": "Conjunto leads",
                      "ageMin": 25,
                      "ageMax": 54,
                      "country": "{{country}}",
                      "city": {{cityJson}},
                      "radiusKm": {{radiusJson}},
                      "interests": [{{interestJson}}],
                      "ads": [
                        {
                          "id": "{{AdId}}",
                          "name": "Anúncio leads",
                          "destinationUrl": "{{destinationUrl}}",
                          "creative": { "kind": "{{creativeKind}}", "id": "{{creative}}" }
                        }
                      ]
                    }
                  ]
                }{{recommendation}}
              ]
            }
            """;
    }
}
