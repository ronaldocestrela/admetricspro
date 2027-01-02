namespace Agents.Domain.Paid;

/// <summary>
/// Referência de criativo citada pelo anúncio.
/// </summary>
/// <param name="Kind">Origem do criativo.</param>
/// <param name="Id">Identificador do post ou do ativo.</param>
public sealed record PaidCreativeReference(PaidCreativeKind Kind, Guid Id);
