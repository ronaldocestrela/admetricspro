namespace Agents.Contracts.Strategy;

/// <summary>
/// Estratégia digital vigente de um workspace. Contrato público para o host, o social e o tráfego pago.
/// Não inclui prompt, resposta crua do modelo nem termos proibidos congelados.
/// </summary>
/// <param name="StrategyProposalId">Identificador da proposta <c>Strategist</c> aprovada.</param>
/// <param name="WorkspaceId">Workspace dono da estratégia.</param>
/// <param name="Version">Versão da proposta vigente.</param>
/// <param name="DecidedAtUtc">Instante UTC da aprovação.</param>
/// <param name="Schema">Schema do documento, <c>agents.strategy.v1</c>.</param>
/// <param name="Positioning">Posicionamento.</param>
/// <param name="Offer">Oferta.</param>
/// <param name="Icp">ICP.</param>
/// <param name="Market">Praça.</param>
/// <param name="Funnel">Funil em três etapas.</param>
/// <param name="ChannelMix">Mix de canais com papel e fatia paga.</param>
/// <param name="PaidReserve">Reserva nomeada da verba, ou nulo.</param>
/// <param name="Messages">Mensagens por etapa do funil.</param>
/// <param name="Kpis">Indicadores com baseline nulo quando não há métrica.</param>
/// <param name="Plan">Plano 30/60/90.</param>
/// <param name="Hypotheses">Hipóteses de teste.</param>
/// <param name="Gaps">Lacunas copiadas do pacote de entrada.</param>
/// <param name="Input">Metadados de entrada, sem prompt.</param>
public sealed record CurrentStrategyDto(
    Guid StrategyProposalId,
    Guid WorkspaceId,
    int Version,
    DateTime DecidedAtUtc,
    string Schema,
    string Positioning,
    string Offer,
    string Icp,
    CurrentStrategyMarketDto Market,
    CurrentStrategyFunnelDto Funnel,
    IReadOnlyList<CurrentStrategyChannelMixItemDto> ChannelMix,
    CurrentStrategyPaidReserveDto? PaidReserve,
    CurrentStrategyMessagesDto Messages,
    IReadOnlyList<CurrentStrategyKpiDto> Kpis,
    CurrentStrategyPlanDto Plan,
    IReadOnlyList<CurrentStrategyHypothesisDto> Hypotheses,
    IReadOnlyList<string> Gaps,
    CurrentStrategyInputDto Input);

/// <summary>
/// Praça citada na estratégia vigente.
/// </summary>
/// <param name="Country">País.</param>
/// <param name="City">Cidade, ou nulo.</param>
public sealed record CurrentStrategyMarketDto(string Country, string? City);

/// <summary>
/// Ação principal de uma etapa do funil.
/// </summary>
/// <param name="Action">Texto da ação.</param>
public sealed record CurrentStrategyFunnelStepDto(string Action);

/// <summary>
/// Funil em três etapas fixas.
/// </summary>
/// <param name="Attract">Atrair.</param>
/// <param name="Capture">Capturar.</param>
/// <param name="Convert">Converter.</param>
public sealed record CurrentStrategyFunnelDto(
    CurrentStrategyFunnelStepDto Attract,
    CurrentStrategyFunnelStepDto Capture,
    CurrentStrategyFunnelStepDto Convert);

/// <summary>
/// Item do mix da estratégia vigente.
/// </summary>
/// <param name="Channel">Nome do canal de aquisição.</param>
/// <param name="Role">Papel: Organic, Paid ou Both.</param>
/// <param name="Connected">Se o canal estava conectado na corrida.</param>
/// <param name="Active">Se a estratégia promete o canal já ativo.</param>
/// <param name="PaidSharePercent">Percentual da verba paga, quando houver.</param>
public sealed record CurrentStrategyChannelMixItemDto(
    string Channel,
    string Role,
    bool Connected,
    bool Active,
    decimal? PaidSharePercent);

/// <summary>
/// Reserva nomeada da verba paga.
/// </summary>
/// <param name="Name">Nome da reserva.</param>
/// <param name="Percent">Percentual reservado.</param>
public sealed record CurrentStrategyPaidReserveDto(string Name, decimal Percent);

/// <summary>
/// Mensagens por etapa do funil.
/// </summary>
/// <param name="Attract">Mensagem de atração.</param>
/// <param name="Capture">Mensagem de captura.</param>
/// <param name="Convert">Mensagem de conversão.</param>
public sealed record CurrentStrategyMessagesDto(string Attract, string Capture, string Convert);

/// <summary>
/// KPI da estratégia vigente.
/// </summary>
/// <param name="Name">Nome do indicador.</param>
/// <param name="Baseline">Linha de base, ou nulo.</param>
/// <param name="Target">Meta.</param>
public sealed record CurrentStrategyKpiDto(string Name, decimal? Baseline, decimal Target);

/// <summary>
/// Item acionável do plano.
/// </summary>
/// <param name="Action">Ação.</param>
/// <param name="Owner">Dono: Agency ou Client.</param>
public sealed record CurrentStrategyPlanItemDto(string Action, string Owner);

/// <summary>
/// Plano 30/60/90.
/// </summary>
/// <param name="D30">Itens de 30 dias.</param>
/// <param name="D60">Itens de 60 dias.</param>
/// <param name="D90">Itens de 90 dias.</param>
public sealed record CurrentStrategyPlanDto(
    IReadOnlyList<CurrentStrategyPlanItemDto> D30,
    IReadOnlyList<CurrentStrategyPlanItemDto> D60,
    IReadOnlyList<CurrentStrategyPlanItemDto> D90);

/// <summary>
/// Hipótese de teste da estratégia vigente.
/// </summary>
/// <param name="Statement">Enunciado.</param>
/// <param name="Channel">Canal do dossiê.</param>
/// <param name="StopCriterion">Critério de parada.</param>
public sealed record CurrentStrategyHypothesisDto(string Statement, string Channel, string StopCriterion);

/// <summary>
/// Metadados de entrada da estratégia vigente, sem prompt.
/// </summary>
/// <param name="DossierId">Revisão do dossiê.</param>
/// <param name="DossierVersion">Versão do dossiê.</param>
/// <param name="MonthlyMediaBudget">Orçamento mensal do dossiê.</param>
/// <param name="Channels">Canais do dossiê.</param>
/// <param name="Offer">Oferta do dossiê.</param>
/// <param name="Icp">ICP do dossiê.</param>
/// <param name="Market">Praça do dossiê.</param>
/// <param name="SeoReportId">Relatório SEO citado, ou nulo.</param>
/// <param name="GeoReportId">Relatório GEO citado, ou nulo.</param>
/// <param name="PaidMetricsPresent">Há métrica paga no pacote.</param>
/// <param name="SocialMetricsPresent">Há métrica social no pacote.</param>
/// <param name="ConnectedChannels">Canais conectados no instante da corrida.</param>
public sealed record CurrentStrategyInputDto(
    Guid DossierId,
    int DossierVersion,
    decimal MonthlyMediaBudget,
    IReadOnlyList<string> Channels,
    string Offer,
    string Icp,
    CurrentStrategyMarketDto Market,
    Guid? SeoReportId,
    Guid? GeoReportId,
    bool PaidMetricsPresent,
    bool SocialMetricsPresent,
    IReadOnlyList<string> ConnectedChannels);
