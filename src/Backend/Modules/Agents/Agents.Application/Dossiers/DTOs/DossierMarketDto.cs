namespace Agents.Application.Dossiers.DTOs;

/// <summary>
/// Praça do dossiê exposta pela API.
/// </summary>
/// <param name="Country">País, texto livre já aparado.</param>
/// <param name="City">Cidade já aparada, ou nulo quando o briefing não informa cidade.</param>
public sealed record DossierMarketDto(string Country, string? City);
