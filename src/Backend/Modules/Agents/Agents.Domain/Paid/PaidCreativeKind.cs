namespace Agents.Domain.Paid;

/// <summary>
/// Origem do criativo citado pelo anúncio do plano.
/// </summary>
public enum PaidCreativeKind
{
    /// <summary>
    /// Post orgânico aprovado com mídia.
    /// </summary>
    OrganicPost = 1,

    /// <summary>
    /// Ativo já presente no Creative Hub.
    /// </summary>
    CreativeHub = 2,
}
