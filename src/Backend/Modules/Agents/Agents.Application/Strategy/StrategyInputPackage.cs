using Agents.Domain.Dossiers;

namespace Agents.Application.Strategy;

/// <summary>
/// Achado copiado do relatório de site, sem HTML bruto.
/// </summary>
/// <param name="Code">Código estável.</param>
/// <param name="Severity">Severidade.</param>
/// <param name="Url">URL opcional.</param>
/// <param name="Evidence">Evidência curta.</param>
/// <param name="Recommendation">Recomendação curta.</param>
public sealed record StrategyFindingSlice(
    string Code,
    string Severity,
    string? Url,
    string Evidence,
    string Recommendation);

/// <summary>
/// Recorte do dossiê vigente usado pelo estrategista.
/// </summary>
/// <param name="Id">Identificador da revisão.</param>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="Version">Versão vigente.</param>
/// <param name="SiteUrl">URL https do site.</param>
/// <param name="Offer">Oferta.</param>
/// <param name="Icp">ICP.</param>
/// <param name="MonthlyMediaBudget">Orçamento mensal. Zero é válido.</param>
/// <param name="Channels">Canais autorizados.</param>
/// <param name="Country">País da praça.</param>
/// <param name="City">Cidade, ou nulo.</param>
/// <param name="ForbiddenTerms">Termos proibidos do dossiê.</param>
/// <param name="Competitors">Concorrentes.</param>
/// <param name="DisallowedClaims">Promessas vedadas.</param>
public sealed record StrategyDossierSlice(
    Guid Id,
    Guid WorkspaceId,
    int Version,
    string SiteUrl,
    string Offer,
    string Icp,
    decimal MonthlyMediaBudget,
    IReadOnlyList<AcquisitionChannel> Channels,
    string Country,
    string? City,
    IReadOnlyList<string> ForbiddenTerms,
    IReadOnlyList<string> Competitors,
    IReadOnlyList<string> DisallowedClaims);

/// <summary>
/// Recorte do Brand Voice. Nulo no pacote significa lacuna, não falha.
/// </summary>
/// <param name="Id">Identificador do perfil.</param>
/// <param name="Tone">Tom de voz.</param>
/// <param name="Persona">Persona.</param>
/// <param name="ForbiddenTerms">Termos proibidos da marca.</param>
public sealed record StrategyBrandVoiceSlice(
    Guid Id,
    string Tone,
    string Persona,
    IReadOnlyList<string> ForbiddenTerms);

/// <summary>
/// Recorte de relatório SEO ou GEO. Achados sem HTML.
/// </summary>
/// <param name="ReportId">Identificador do relatório.</param>
/// <param name="Kind">Seo ou Geo.</param>
/// <param name="Approved">Verdadeiro quando a proposta vigente daquele kind está aprovada.</param>
/// <param name="Findings">Achados copiados, sem HTML.</param>
public sealed record StrategySiteReportSlice(
    Guid ReportId,
    string Kind,
    bool Approved,
    IReadOnlyList<StrategyFindingSlice> Findings);

/// <summary>
/// Conexões do workspace no instante da montagem.
/// </summary>
/// <param name="HasPaidAccount">Há conta de anúncio conectada.</param>
/// <param name="HasOrganicConnection">Há conexão orgânica.</param>
/// <param name="PaidPlatforms">Plataformas pagas conectadas.</param>
public sealed record StrategyConnectionsSlice(
    bool HasPaidAccount,
    bool HasOrganicConnection,
    IReadOnlyList<string> PaidPlatforms);

/// <summary>
/// Campanha agregada da janela. Sem métrica o valor permanece nulo.
/// </summary>
/// <param name="CampaignId">Identificador da campanha.</param>
/// <param name="Platform">Plataforma.</param>
/// <param name="Spend">Investimento, ou nulo.</param>
/// <param name="Clicks">Cliques, ou nulo.</param>
/// <param name="Conversions">Conversões, ou nulo.</param>
/// <param name="Cpa">CPA, ou nulo.</param>
public sealed record StrategyPaidCampaignSlice(
    Guid CampaignId,
    string Platform,
    decimal? Spend,
    long? Clicks,
    decimal? Conversions,
    decimal? Cpa);

/// <summary>
/// Métricas pagas da janela de 28 dias. Lista vazia de campanhas permanece vazia.
/// </summary>
/// <param name="Campaigns">Campanhas da janela. Vazia quando a conta existe e não há linha.</param>
/// <param name="Spend">Investimento agregado, ou nulo se não houver linha.</param>
/// <param name="Clicks">Cliques agregados, ou nulo.</param>
/// <param name="Conversions">Conversões agregadas, ou nulo.</param>
/// <param name="Cpa">CPA agregado, ou nulo.</param>
public sealed record StrategyPaidMetricsSlice(
    IReadOnlyList<StrategyPaidCampaignSlice> Campaigns,
    decimal? Spend,
    long? Clicks,
    decimal? Conversions,
    decimal? Cpa);

/// <summary>
/// Métricas sociais da janela. Números nulos quando a rede está conectada e a métrica não foi medida.
/// </summary>
/// <param name="Platforms">Redes orgânicas conectadas.</param>
/// <param name="Followers">Seguidores, ou nulo.</param>
/// <param name="Engagement">Engajamento, ou nulo.</param>
public sealed record StrategySocialMetricsSlice(
    IReadOnlyList<string> Platforms,
    int? Followers,
    decimal? Engagement);

/// <summary>
/// Fontes já copiadas pelo host. O builder não consulta repositório.
/// </summary>
/// <param name="WorkspaceId">Workspace da corrida.</param>
/// <param name="Dossier">Dossiê vigente, ou nulo.</param>
/// <param name="BrandVoice">Brand Voice, ou nulo.</param>
/// <param name="Seo">Recorte SEO, ou nulo.</param>
/// <param name="Geo">Recorte GEO, ou nulo.</param>
/// <param name="Connections">Conexões, ou nulo.</param>
/// <param name="WindowStartUtc">Início da janela UTC.</param>
/// <param name="WindowEndUtc">Fim da janela UTC.</param>
/// <param name="PaidMetrics">Métricas pagas, ou nulo.</param>
/// <param name="SocialMetrics">Métricas sociais, ou nulo.</param>
/// <param name="HasPaidAccount">Há conta paga conectada.</param>
public sealed record StrategyInputSources(
    Guid WorkspaceId,
    StrategyDossierSlice? Dossier,
    StrategyBrandVoiceSlice? BrandVoice,
    StrategySiteReportSlice? Seo,
    StrategySiteReportSlice? Geo,
    StrategyConnectionsSlice? Connections,
    DateTime WindowStartUtc,
    DateTime WindowEndUtc,
    StrategyPaidMetricsSlice? PaidMetrics,
    StrategySocialMetricsSlice? SocialMetrics,
    bool HasPaidAccount);

/// <summary>
/// Pacote de entrada do estrategista. Campos nulos são lacunas explícitas.
/// </summary>
/// <param name="Dossier">Dossiê vigente.</param>
/// <param name="BrandVoice">Brand Voice, ou nulo.</param>
/// <param name="Seo">SEO, ou nulo.</param>
/// <param name="Geo">GEO, ou nulo.</param>
/// <param name="Connections">Conexões.</param>
/// <param name="WindowStartUtc">Início da janela de 28 dias UTC.</param>
/// <param name="WindowEndUtc">Fim da janela UTC.</param>
/// <param name="PaidMetrics">Métricas pagas, ou nulo.</param>
/// <param name="SocialMetrics">Métricas sociais, ou nulo.</param>
/// <param name="Gaps">Lacunas estáveis.</param>
public sealed record StrategyInputPackage(
    StrategyDossierSlice Dossier,
    StrategyBrandVoiceSlice? BrandVoice,
    StrategySiteReportSlice? Seo,
    StrategySiteReportSlice? Geo,
    StrategyConnectionsSlice? Connections,
    DateTime WindowStartUtc,
    DateTime WindowEndUtc,
    StrategyPaidMetricsSlice? PaidMetrics,
    StrategySocialMetricsSlice? SocialMetrics,
    IReadOnlyList<string> Gaps);
