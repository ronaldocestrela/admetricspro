namespace WebApi.Controllers.v1;

/// <summary>
/// Corpo do PUT do dossiê do cliente. Identificador, versão e status não entram no pedido.
/// </summary>
/// <param name="SiteUrl">URL absoluta https do site.</param>
/// <param name="Offer">Oferta do cliente.</param>
/// <param name="Icp">ICP do cliente.</param>
/// <param name="MonthlyMediaBudget">Orçamento mensal de mídia. Zero é válido.</param>
/// <param name="Channels">Nomes dos canais de <c>AcquisitionChannel</c>. Lista vazia é válida.</param>
/// <param name="Market">Praça. O país é obrigatório.</param>
/// <param name="Restrictions">Restrições extras. Ausência vira listas vazias.</param>
/// <param name="DestinationHostAllowlist">Hosts extras de URL de destino. Ausência vira lista vazia.</param>
public sealed record UpsertClientDossierRequest(
    string? SiteUrl,
    string? Offer,
    string? Icp,
    decimal MonthlyMediaBudget,
    IReadOnlyList<string>? Channels,
    DossierMarketRequest? Market,
    DossierRestrictionsRequest? Restrictions,
    IReadOnlyList<string>? DestinationHostAllowlist = null);

/// <summary>
/// Praça enviada no corpo do dossiê.
/// </summary>
/// <param name="Country">País em texto livre.</param>
/// <param name="City">Cidade, ou nulo.</param>
public sealed record DossierMarketRequest(string? Country, string? City);

/// <summary>
/// Restrições extras enviadas no corpo do dossiê.
/// </summary>
/// <param name="ForbiddenTerms">Termos proibidos extras. Nulo vira lista vazia.</param>
/// <param name="Competitors">Concorrentes. Nulo vira lista vazia.</param>
/// <param name="DisallowedClaims">Promessas que não podem ser feitas. Nulo vira lista vazia.</param>
public sealed record DossierRestrictionsRequest(
    IReadOnlyList<string>? ForbiddenTerms,
    IReadOnlyList<string>? Competitors,
    IReadOnlyList<string>? DisallowedClaims);
