namespace SiteIntelligence.Application.Seo;

/// <summary>
/// Motivo pelo qual a seção de velocidade ficou NotMeasured.
/// </summary>
public enum SeoSpeedNotMeasuredReason
{
    /// <summary>
    /// Sem motivo: a seção foi medida.
    /// </summary>
    None = 0,

    /// <summary>
    /// A chave do PageSpeed não está configurada.
    /// </summary>
    MissingApiKey = 1,

    /// <summary>
    /// O provedor falhou ou devolveu payload inválido.
    /// </summary>
    ProviderFailed = 2,
}
