namespace Agents.Domain.Dossiers;

/// <summary>
/// Tetos do contrato do dossiê do cliente.
/// </summary>
public static class DossierLimits
{
    /// <summary>
    /// Tamanho máximo da URL do site, já aparada.
    /// </summary>
    public const int MaxSiteUrlLength = 2048;

    /// <summary>
    /// Tamanho máximo da oferta, já aparada.
    /// </summary>
    public const int MaxOfferLength = 1000;

    /// <summary>
    /// Tamanho máximo do ICP, já aparado.
    /// </summary>
    public const int MaxIcpLength = 1000;

    /// <summary>
    /// Tamanho máximo do país e da cidade, já aparados.
    /// </summary>
    public const int MaxMarketTextLength = 80;

    /// <summary>
    /// Quantidade máxima de itens em cada lista de restrição.
    /// </summary>
    public const int MaxRestrictionItems = 20;

    /// <summary>
    /// Tamanho máximo de cada item de restrição, já aparado.
    /// </summary>
    public const int MaxRestrictionItemLength = 120;

    /// <summary>
    /// Quantidade máxima de hosts na allowlist de URL de destino.
    /// </summary>
    public const int MaxDestinationHostAllowlistItems = 5;

    /// <summary>
    /// Tamanho máximo de um host da allowlist, já aparado.
    /// </summary>
    public const int MaxDestinationHostLength = 253;
}
