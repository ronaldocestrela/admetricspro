namespace SocialPublishing.Domain.Ideation;

/// <summary>
/// Chaves estáveis de citação da estratégia vigente. O documento aprovado ainda não persiste id por item.
/// </summary>
public static class StrategyCitationKeys
{
    /// <summary>
    /// Monta o conjunto de citações aceitas a partir da quantidade de itens 30/60/90.
    /// </summary>
    /// <param name="d30">Quantidade de itens do horizonte de 30 dias.</param>
    /// <param name="d60">Quantidade de itens do horizonte de 60 dias.</param>
    /// <param name="d90">Quantidade de itens do horizonte de 90 dias.</param>
    /// <returns>Chaves <c>plan.d30.{i}</c>, <c>plan.d60.{i}</c>, <c>plan.d90.{i}</c> e as três mensagens de funil.</returns>
    public static IReadOnlySet<string> FromPlanCounts(int d30, int d60, int d90)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal)
        {
            "message.attract",
            "message.capture",
            "message.convert",
        };

        AddPlanKeys(keys, "plan.d30", d30);
        AddPlanKeys(keys, "plan.d60", d60);
        AddPlanKeys(keys, "plan.d90", d90);
        return keys;
    }

    private static void AddPlanKeys(HashSet<string> keys, string prefix, int count)
    {
        for (var i = 0; i < count; i++)
        {
            keys.Add($"{prefix}.{i}");
        }
    }
}
