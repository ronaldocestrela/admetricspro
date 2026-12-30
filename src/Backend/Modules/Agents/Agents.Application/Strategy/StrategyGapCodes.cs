namespace Agents.Application.Strategy;

/// <summary>
/// Códigos estáveis das lacunas do pacote de entrada. Métrica ausente vira lacuna, nunca zero.
/// </summary>
public static class StrategyGapCodes
{
    /// <summary>Brand Voice ausente no workspace.</summary>
    public const string BrandVoice = "brandVoice";

    /// <summary>Nenhum relatório SEO não descartado.</summary>
    public const string SeoReport = "seoReport";

    /// <summary>Nenhum relatório GEO não descartado.</summary>
    public const string GeoReport = "geoReport";

    /// <summary>Há relatório SEO, mas a proposta ainda não está aprovada.</summary>
    public const string SeoUnapproved = "seoUnapproved";

    /// <summary>Há relatório GEO, mas a proposta ainda não está aprovada.</summary>
    public const string GeoUnapproved = "geoUnapproved";

    /// <summary>Workspace sem conta de mídia paga conectada.</summary>
    public const string PaidMetrics = "paidMetrics";

    /// <summary>Workspace sem conexão orgânica, ou sem métrica social medida.</summary>
    public const string SocialMetrics = "socialMetrics";
}
