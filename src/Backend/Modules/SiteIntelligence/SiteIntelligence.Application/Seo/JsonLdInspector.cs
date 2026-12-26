using System.Text.Json;

namespace SiteIntelligence.Application.Seo;

/// <summary>
/// Lê tipos e nomes de blocos JSON-LD sem lançar para JSON inválido.
/// </summary>
internal static class JsonLdInspector
{
    /// <summary>
    /// Indica se algum bloco declara o tipo informado, inclusive em @graph.
    /// </summary>
    public static bool HasType(IReadOnlyList<string> documents, string typeName) =>
        EnumerateObjects(documents).Any(node => TypeMatches(node, typeName));

    /// <summary>
    /// Obtém o name de Organization ou LocalBusiness, ou nulo quando ausente.
    /// </summary>
    public static string? ReadOrganizationName(IReadOnlyList<string> documents)
    {
        foreach (var node in EnumerateObjects(documents))
        {
            if (!TypeMatches(node, "Organization") && !TypeMatches(node, "LocalBusiness"))
            {
                continue;
            }

            if (node.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String)
            {
                var value = name.GetString()?.Trim();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }

            return string.Empty;
        }

        return null;
    }

    private static IEnumerable<JsonElement> EnumerateObjects(IReadOnlyList<string> documents)
    {
        foreach (var document in documents)
        {
            JsonDocument parsed;
            try
            {
                parsed = JsonDocument.Parse(document);
            }
            catch (JsonException)
            {
                continue;
            }

            using (parsed)
            {
                foreach (var node in Walk(parsed.RootElement))
                {
                    yield return node.Clone();
                }
            }
        }
    }

    private static IEnumerable<JsonElement> Walk(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                foreach (var nested in Walk(item))
                {
                    yield return nested;
                }
            }

            yield break;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            yield break;
        }

        yield return element;
        if (element.TryGetProperty("@graph", out var graph))
        {
            foreach (var nested in Walk(graph))
            {
                yield return nested;
            }
        }
    }

    private static bool TypeMatches(JsonElement node, string typeName)
    {
        if (!node.TryGetProperty("@type", out var type))
        {
            return false;
        }

        if (type.ValueKind == JsonValueKind.String)
        {
            return string.Equals(type.GetString(), typeName, StringComparison.OrdinalIgnoreCase);
        }

        if (type.ValueKind == JsonValueKind.Array)
        {
            return type.EnumerateArray().Any(item =>
                item.ValueKind == JsonValueKind.String
                && string.Equals(item.GetString(), typeName, StringComparison.OrdinalIgnoreCase));
        }

        return false;
    }
}
