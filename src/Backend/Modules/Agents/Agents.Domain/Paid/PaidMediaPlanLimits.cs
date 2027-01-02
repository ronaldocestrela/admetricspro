namespace Agents.Domain.Paid;

/// <summary>
/// Tetos do contrato do plano de mídia paga.
/// </summary>
public static class PaidMediaPlanLimits
{
    /// <summary>
    /// Quantidade máxima de interesses em um conjunto.
    /// </summary>
    public const int MaxInterests = 25;

    /// <summary>
    /// Tamanho máximo do nome de campanha, conjunto ou anúncio, já aparado.
    /// </summary>
    public const int MaxNameLength = 200;

    /// <summary>
    /// Tamanho máximo da URL de destino.
    /// </summary>
    public const int MaxDestinationUrlLength = 2048;

    /// <summary>
    /// Tamanho máximo de um interesse, já aparado.
    /// </summary>
    public const int MaxInterestLength = 80;

    /// <summary>
    /// Idade mínima aceita no público.
    /// </summary>
    public const int MinAge = 18;

    /// <summary>
    /// Idade máxima aceita no público.
    /// </summary>
    public const int MaxAge = 65;
}
