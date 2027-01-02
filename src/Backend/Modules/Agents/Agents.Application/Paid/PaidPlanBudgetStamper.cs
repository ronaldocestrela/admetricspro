using System.Text.Json.Nodes;
using Agents.Domain.Paid;

namespace Agents.Application.Paid;

/// <summary>
/// Carimba no JSON do plano a verba aprovada. O modelo não escolhe esse bloco.
/// </summary>
public static class PaidPlanBudgetStamper
{
    /// <summary>
    /// Grava <c>approvedBudget</c> com valor, moeda, intervalo e ids prontos para subir.
    /// JSON inválido volta inalterado.
    /// </summary>
    /// <param name="payloadJson">JSON do plano.</param>
    /// <param name="budget">Verba extraída dos itens <c>ReadyToLaunch</c>.</param>
    /// <returns>JSON carimbado ou o original.</returns>
    public static string Stamp(string payloadJson, PaidLaunchBudget budget)
    {
        ArgumentNullException.ThrowIfNull(budget);
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return payloadJson;
        }

        JsonNode? node;
        try
        {
            node = JsonNode.Parse(payloadJson);
        }
        catch (System.Text.Json.JsonException)
        {
            return payloadJson;
        }

        if (node is not JsonObject root)
        {
            return payloadJson;
        }

        var ids = new JsonArray();
        foreach (var id in budget.ReadyItemIds)
        {
            ids.Add(id.ToString());
        }

        root["approvedBudget"] = new JsonObject
        {
            ["amount"] = budget.Amount,
            ["currency"] = budget.Currency,
            ["days"] = budget.Days,
            ["readyItemIds"] = ids,
        };

        return root.ToJsonString();
    }
}
