namespace BuildingBlocks.Application.Tenants.Queries.GetTenantAgentUsageCeilings;

/// <summary>
/// Tetos mensais de tokens, imagens, segundos de vídeo e crawls do plano do inquilino.
/// </summary>
/// <param name="Tier">Nome do tier comercial.</param>
/// <param name="MonthlyLanguageTokens">Teto mensal de tokens de linguagem.</param>
/// <param name="MonthlyImages">Teto mensal de imagens.</param>
/// <param name="MonthlyVideoSeconds">Teto mensal de segundos de vídeo.</param>
/// <param name="MonthlySiteCrawls">Teto mensal de crawls de site.</param>
public sealed record TenantAgentUsageCeilingsDto(
    string Tier,
    int MonthlyLanguageTokens,
    int MonthlyImages,
    int MonthlyVideoSeconds,
    int MonthlySiteCrawls);
