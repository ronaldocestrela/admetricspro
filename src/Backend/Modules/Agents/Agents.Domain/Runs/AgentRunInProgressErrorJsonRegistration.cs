using System.Text.Json;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain.Runs;

/// <summary>
/// Liga a leitura de <see cref="AgentRunInProgressError"/> no JSON de <c>Result</c>.
/// </summary>
public static class AgentRunInProgressErrorJsonRegistration
{
    /// <summary>
    /// Registra o gancho que reconstrói o conflito com <see cref="AgentRunInProgressError.RunId"/>.
    /// </summary>
    public static void Register()
    {
        ErrorJsonSpecialization.Resolve = static (error, element) =>
        {
            if (!string.Equals(error.Code, "Agents.RunInProgress", StringComparison.Ordinal))
            {
                return null;
            }

            if (!TryReadRunId(element, out var runId))
            {
                return null;
            }

            return new AgentRunInProgressError(runId);
        };
    }

    private static bool TryReadRunId(JsonElement element, out Guid runId)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (property.NameEquals("runId") || property.NameEquals("RunId"))
            {
                if (property.Value.ValueKind == JsonValueKind.String
                    && Guid.TryParse(property.Value.GetString(), out runId))
                {
                    return true;
                }

                runId = Guid.Empty;
                return false;
            }
        }

        runId = Guid.Empty;
        return false;
    }
}
