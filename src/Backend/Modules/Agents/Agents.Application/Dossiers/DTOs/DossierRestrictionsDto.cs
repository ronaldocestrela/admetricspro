namespace Agents.Application.Dossiers.DTOs;

/// <summary>
/// Restrições extras do dossiê expostas pela API.
/// </summary>
/// <param name="ForbiddenTerms">Termos proibidos extras.</param>
/// <param name="Competitors">Concorrentes nomeados no briefing.</param>
/// <param name="DisallowedClaims">Promessas que não podem ser feitas.</param>
public sealed record DossierRestrictionsDto(
    IReadOnlyList<string> ForbiddenTerms,
    IReadOnlyList<string> Competitors,
    IReadOnlyList<string> DisallowedClaims);
