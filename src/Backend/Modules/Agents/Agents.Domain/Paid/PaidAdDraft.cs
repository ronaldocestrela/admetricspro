namespace Agents.Domain.Paid;

/// <summary>
/// Anúncio rascunho do plano.
/// </summary>
/// <param name="Id">Identificador estável do item no plano.</param>
/// <param name="Name">Nome aparado.</param>
/// <param name="DestinationUrl">URL https de destino.</param>
/// <param name="Creative">Criativo citado.</param>
public sealed record PaidAdDraft(
    Guid Id,
    string Name,
    string DestinationUrl,
    PaidCreativeReference Creative);
