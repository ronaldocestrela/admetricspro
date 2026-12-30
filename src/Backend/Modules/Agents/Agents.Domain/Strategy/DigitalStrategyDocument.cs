using System.Text.Json;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain.Strategy;

/// <summary>
/// Papel do canal no mix da estratégia.
/// </summary>
public enum StrategyChannelRole
{
    /// <summary>Canal orgânico.</summary>
    Organic = 1,

    /// <summary>Canal pago.</summary>
    Paid = 2,

    /// <summary>Canal orgânico e pago.</summary>
    Both = 3,
}

/// <summary>
/// Dono de um item do plano 30/60/90.
/// </summary>
public enum StrategyPlanOwner
{
    /// <summary>A agência executa.</summary>
    Agency = 1,

    /// <summary>O cliente executa.</summary>
    Client = 2,
}

/// <summary>
/// Praça citada no documento.
/// </summary>
/// <param name="Country">País.</param>
/// <param name="City">Cidade, ou nulo.</param>
public sealed record StrategyMarket(string Country, string? City);

/// <summary>
/// Ação principal de uma etapa do funil.
/// </summary>
/// <param name="Action">Texto da ação.</param>
public sealed record StrategyFunnelStep(string Action);

/// <summary>
/// Funil em três etapas fixas.
/// </summary>
/// <param name="Attract">Atrair.</param>
/// <param name="Capture">Capturar.</param>
/// <param name="Convert">Converter.</param>
public sealed record StrategyFunnel(StrategyFunnelStep Attract, StrategyFunnelStep Capture, StrategyFunnelStep Convert);

/// <summary>
/// Item do mix: um canal do dossiê, papel, conexão e fatia paga opcional.
/// </summary>
/// <param name="Channel">Nome de <c>AcquisitionChannel</c>.</param>
/// <param name="Role">Papel no mix.</param>
/// <param name="Connected">Se o canal está conectado agora.</param>
/// <param name="Active">Se a estratégia promete o canal já ativo.</param>
/// <param name="PaidSharePercent">Percentual da verba paga, quando houver.</param>
public sealed record StrategyChannelMixItem(
    string Channel,
    StrategyChannelRole Role,
    bool Connected,
    bool Active,
    decimal? PaidSharePercent);

/// <summary>
/// Reserva nomeada da verba paga.
/// </summary>
/// <param name="Name">Nome da reserva.</param>
/// <param name="Percent">Percentual reservado.</param>
public sealed record StrategyPaidReserve(string Name, decimal Percent);

/// <summary>
/// Mensagens por etapa do funil.
/// </summary>
/// <param name="Attract">Mensagem de atração.</param>
/// <param name="Capture">Mensagem de captura.</param>
/// <param name="Convert">Mensagem de conversão.</param>
public sealed record StrategyMessages(string Attract, string Capture, string Convert);

/// <summary>
/// KPI com baseline nulo quando não há métrica.
/// </summary>
/// <param name="Name">Nome do indicador.</param>
/// <param name="Baseline">Linha de base, ou nulo.</param>
/// <param name="Target">Meta.</param>
public sealed record StrategyKpi(string Name, decimal? Baseline, decimal Target);

/// <summary>
/// Item acionável do plano.
/// </summary>
/// <param name="Action">Ação.</param>
/// <param name="Owner">Dono: Agency ou Client.</param>
public sealed record StrategyPlanItem(string Action, StrategyPlanOwner Owner);

/// <summary>
/// Plano 30/60/90.
/// </summary>
/// <param name="D30">Itens de 30 dias.</param>
/// <param name="D60">Itens de 60 dias.</param>
/// <param name="D90">Itens de 90 dias.</param>
public sealed record StrategyPlan(
    IReadOnlyList<StrategyPlanItem> D30,
    IReadOnlyList<StrategyPlanItem> D60,
    IReadOnlyList<StrategyPlanItem> D90);

/// <summary>
/// Hipótese de teste com canal e critério de parada.
/// </summary>
/// <param name="Statement">Enunciado.</param>
/// <param name="Channel">Canal do dossiê.</param>
/// <param name="StopCriterion">Critério de parada.</param>
public sealed record StrategyHypothesis(string Statement, string Channel, string StopCriterion);

/// <summary>
/// Metadados de entrada gravados no documento, sem prompt.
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
public sealed record StrategyDocumentInput(
    Guid DossierId,
    int DossierVersion,
    decimal MonthlyMediaBudget,
    IReadOnlyList<string> Channels,
    string Offer,
    string Icp,
    StrategyMarket Market,
    Guid? SeoReportId,
    Guid? GeoReportId,
    bool PaidMetricsPresent,
    bool SocialMetricsPresent,
    IReadOnlyList<string> ConnectedChannels);

/// <summary>
/// Documento da estratégia digital no schema <c>agents.strategy.v1</c>.
/// A fábrica devolve <see cref="Result{T}"/> e não lança para falha de contrato.
/// </summary>
public sealed class DigitalStrategyDocument
{
    /// <summary>
    /// Schema canônico do documento.
    /// </summary>
    public const string Schema = "agents.strategy.v1";

    /// <summary>
    /// Teto de caracteres do posicionamento.
    /// </summary>
    public const int MaxPositioningLength = 2000;

    /// <summary>
    /// Teto de caracteres da oferta e do ICP.
    /// </summary>
    public const int MaxOfferLength = 1000;

    private DigitalStrategyDocument(
        string payloadJson,
        string positioning,
        string offer,
        string icp,
        StrategyMarket market,
        StrategyFunnel funnel,
        IReadOnlyList<StrategyChannelMixItem> channelMix,
        StrategyPaidReserve? paidReserve,
        StrategyMessages messages,
        IReadOnlyList<StrategyKpi> kpis,
        StrategyPlan plan,
        IReadOnlyList<StrategyHypothesis> hypotheses,
        IReadOnlyList<string> gaps,
        StrategyDocumentInput input,
        IReadOnlyList<string> forbiddenTermsSnapshot)
    {
        PayloadJson = payloadJson;
        Positioning = positioning;
        Offer = offer;
        Icp = icp;
        Market = market;
        Funnel = funnel;
        ChannelMix = channelMix;
        PaidReserve = paidReserve;
        Messages = messages;
        Kpis = kpis;
        Plan = plan;
        Hypotheses = hypotheses;
        Gaps = gaps;
        Input = input;
        ForbiddenTermsSnapshot = forbiddenTermsSnapshot;
    }

    /// <summary>JSON canônico aceito.</summary>
    public string PayloadJson { get; }

    /// <summary>Schema do documento.</summary>
    public string SchemaName => Schema;

    /// <summary>Posicionamento.</summary>
    public string Positioning { get; }

    /// <summary>Oferta.</summary>
    public string Offer { get; }

    /// <summary>ICP.</summary>
    public string Icp { get; }

    /// <summary>Praça.</summary>
    public StrategyMarket Market { get; }

    /// <summary>Funil.</summary>
    public StrategyFunnel Funnel { get; }

    /// <summary>Mix de canais.</summary>
    public IReadOnlyList<StrategyChannelMixItem> ChannelMix { get; }

    /// <summary>Reserva paga, ou nulo.</summary>
    public StrategyPaidReserve? PaidReserve { get; }

    /// <summary>Mensagens.</summary>
    public StrategyMessages Messages { get; }

    /// <summary>KPIs.</summary>
    public IReadOnlyList<StrategyKpi> Kpis { get; }

    /// <summary>Plano 30/60/90.</summary>
    public StrategyPlan Plan { get; }

    /// <summary>Hipóteses.</summary>
    public IReadOnlyList<StrategyHypothesis> Hypotheses { get; }

    /// <summary>Lacunas copiadas do pacote.</summary>
    public IReadOnlyList<string> Gaps { get; }

    /// <summary>Entrada versionada, sem prompt.</summary>
    public StrategyDocumentInput Input { get; }

    /// <summary>Termos proibidos congelados do dossiê e do Brand Voice.</summary>
    public IReadOnlyList<string> ForbiddenTermsSnapshot { get; }

    /// <summary>
    /// Interpreta o JSON e devolve o documento ou falha de contrato.
    /// </summary>
    /// <param name="payloadJson">JSON candidato.</param>
    /// <returns>O documento ou <see cref="AgentsErrors.ProposalInvalid"/> / <see cref="StrategyErrors.MissingOffer"/>.</returns>
    public static Result<DigitalStrategyDocument> Create(string? payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return Result<DigitalStrategyDocument>.Failure(AgentsErrors.ProposalInvalid);
        }

        var trimmed = payloadJson.Trim();
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(trimmed);
        }
        catch (JsonException)
        {
            return Result<DigitalStrategyDocument>.Failure(AgentsErrors.ProposalInvalid);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Result<DigitalStrategyDocument>.Failure(AgentsErrors.ProposalInvalid);
            }

            if (!TryReadString(root, "schema", out var schema) || schema != Schema)
            {
                return Result<DigitalStrategyDocument>.Failure(AgentsErrors.ProposalInvalid);
            }

            if (!TryReadString(root, "positioning", out var positioning)
                || positioning.Length == 0
                || positioning.Length > MaxPositioningLength)
            {
                return Result<DigitalStrategyDocument>.Failure(AgentsErrors.ProposalInvalid);
            }

            TryReadString(root, "offer", out var offer);
            TryReadString(root, "icp", out var icp);
            if (string.IsNullOrWhiteSpace(offer) || string.IsNullOrWhiteSpace(icp))
            {
                return Result<DigitalStrategyDocument>.Failure(StrategyErrors.MissingOffer);
            }

            if (offer.Length > MaxOfferLength || icp.Length > MaxOfferLength)
            {
                return Result<DigitalStrategyDocument>.Failure(AgentsErrors.ProposalInvalid);
            }

            if (!TryReadMarket(root, "market", out var market)
                || !TryReadFunnel(root, out var funnel)
                || !TryReadMix(root, out var mix)
                || !TryReadMessages(root, out var messages)
                || !TryReadKpis(root, out var kpis)
                || !TryReadPlan(root, out var plan)
                || !TryReadHypotheses(root, out var hypotheses)
                || !TryReadStringList(root, "gaps", out var gaps)
                || !TryReadInput(root, out var input)
                || !TryReadStringList(root, "forbiddenTermsSnapshot", out var forbidden))
            {
                return Result<DigitalStrategyDocument>.Failure(AgentsErrors.ProposalInvalid);
            }

            StrategyPaidReserve? reserve = null;
            if (root.TryGetProperty("paidReserve", out var reserveElement)
                && reserveElement.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined)
            {
                if (!TryReadReserve(reserveElement, out reserve))
                {
                    return Result<DigitalStrategyDocument>.Failure(AgentsErrors.ProposalInvalid);
                }
            }

            return Result<DigitalStrategyDocument>.Success(new DigitalStrategyDocument(
                trimmed,
                positioning,
                offer,
                icp,
                market,
                funnel,
                mix,
                reserve,
                messages,
                kpis,
                plan,
                hypotheses,
                gaps,
                input,
                forbidden));
        }
    }

    private static bool TryReadFunnel(JsonElement root, out StrategyFunnel funnel)
    {
        funnel = null!;
        if (!root.TryGetProperty("funnel", out var element) || element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (!TryReadStep(element, "attract", out var attract)
            || !TryReadStep(element, "capture", out var capture)
            || !TryReadStep(element, "convert", out var convert))
        {
            return false;
        }

        funnel = new StrategyFunnel(attract, capture, convert);
        return true;
    }

    private static bool TryReadStep(JsonElement funnel, string name, out StrategyFunnelStep step)
    {
        step = null!;
        if (!funnel.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (!TryReadString(element, "action", out var action) || action.Length == 0)
        {
            return false;
        }

        step = new StrategyFunnelStep(action);
        return true;
    }

    private static bool TryReadMix(JsonElement root, out IReadOnlyList<StrategyChannelMixItem> mix)
    {
        mix = [];
        if (!root.TryGetProperty("channelMix", out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        var items = new List<StrategyChannelMixItem>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object
                || !TryReadString(item, "channel", out var channel)
                || !TryReadString(item, "role", out var roleName)
                || !Enum.TryParse<StrategyChannelRole>(roleName, ignoreCase: false, out var role)
                || !item.TryGetProperty("connected", out var connectedElement)
                || connectedElement.ValueKind is not JsonValueKind.True and not JsonValueKind.False)
            {
                return false;
            }

            var active = item.TryGetProperty("active", out var activeElement)
                && activeElement.ValueKind == JsonValueKind.True;
            decimal? share = null;
            if (item.TryGetProperty("paidSharePercent", out var shareElement)
                && shareElement.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined)
            {
                if (!shareElement.TryGetDecimal(out var parsed))
                {
                    return false;
                }

                share = parsed;
            }

            items.Add(new StrategyChannelMixItem(
                channel,
                role,
                connectedElement.ValueKind == JsonValueKind.True,
                active,
                share));
        }

        mix = items;
        return items.Count > 0;
    }

    private static bool TryReadMessages(JsonElement root, out StrategyMessages messages)
    {
        messages = null!;
        if (!root.TryGetProperty("messages", out var element) || element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (!TryReadString(element, "attract", out var attract)
            || !TryReadString(element, "capture", out var capture)
            || !TryReadString(element, "convert", out var convert)
            || attract.Length == 0
            || capture.Length == 0
            || convert.Length == 0)
        {
            return false;
        }

        messages = new StrategyMessages(attract, capture, convert);
        return true;
    }

    private static bool TryReadKpis(JsonElement root, out IReadOnlyList<StrategyKpi> kpis)
    {
        kpis = [];
        if (!root.TryGetProperty("kpis", out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        var items = new List<StrategyKpi>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object
                || !TryReadString(item, "name", out var name)
                || name.Length == 0
                || !item.TryGetProperty("target", out var targetElement)
                || !targetElement.TryGetDecimal(out var target))
            {
                return false;
            }

            if (name.Contains("CPA", StringComparison.OrdinalIgnoreCase) && target < 0)
            {
                return false;
            }

            decimal? baseline = null;
            if (item.TryGetProperty("baseline", out var baselineElement)
                && baselineElement.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined)
            {
                if (!baselineElement.TryGetDecimal(out var parsedBaseline))
                {
                    return false;
                }

                baseline = parsedBaseline;
            }

            items.Add(new StrategyKpi(name, baseline, target));
        }

        kpis = items;
        return items.Count > 0;
    }

    private static bool TryReadPlan(JsonElement root, out StrategyPlan plan)
    {
        plan = null!;
        if (!root.TryGetProperty("plan", out var element) || element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (!TryReadPlanItems(element, "d30", out var d30)
            || !TryReadPlanItems(element, "d60", out var d60)
            || !TryReadPlanItems(element, "d90", out var d90))
        {
            return false;
        }

        plan = new StrategyPlan(d30, d60, d90);
        return true;
    }

    private static bool TryReadPlanItems(JsonElement plan, string name, out IReadOnlyList<StrategyPlanItem> items)
    {
        items = [];
        if (!plan.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        var list = new List<StrategyPlanItem>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object
                || !TryReadString(item, "action", out var action)
                || action.Length == 0
                || !TryReadString(item, "owner", out var ownerName)
                || !Enum.TryParse<StrategyPlanOwner>(ownerName, ignoreCase: false, out var owner))
            {
                return false;
            }

            list.Add(new StrategyPlanItem(action, owner));
        }

        items = list;
        return list.Count > 0;
    }

    private static bool TryReadHypotheses(JsonElement root, out IReadOnlyList<StrategyHypothesis> hypotheses)
    {
        hypotheses = [];
        if (!root.TryGetProperty("hypotheses", out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        var items = new List<StrategyHypothesis>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object
                || !TryReadString(item, "statement", out var statement)
                || statement.Length == 0
                || !TryReadString(item, "channel", out var channel)
                || channel.Length == 0
                || !TryReadString(item, "stopCriterion", out var stop)
                || stop.Length == 0)
            {
                return false;
            }

            items.Add(new StrategyHypothesis(statement, channel, stop));
        }

        hypotheses = items;
        return items.Count > 0;
    }

    private static bool TryReadInput(JsonElement root, out StrategyDocumentInput input)
    {
        input = null!;
        if (!root.TryGetProperty("input", out var element) || element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (!TryReadString(element, "dossierId", out var dossierIdText)
            || !Guid.TryParse(dossierIdText, out var dossierId)
            || dossierId == Guid.Empty
            || !element.TryGetProperty("dossierVersion", out var versionElement)
            || !versionElement.TryGetInt32(out var version)
            || !element.TryGetProperty("monthlyMediaBudget", out var budgetElement)
            || !budgetElement.TryGetDecimal(out var budget)
            || !TryReadStringList(element, "channels", out var channels)
            || !TryReadString(element, "offer", out var offer)
            || !TryReadString(element, "icp", out var icp)
            || !TryReadMarket(element, "market", out var market)
            || !TryReadBool(element, "paidMetricsPresent", out var paidPresent)
            || !TryReadBool(element, "socialMetricsPresent", out var socialPresent)
            || !TryReadStringList(element, "connectedChannels", out var connected))
        {
            return false;
        }

        Guid? seo = ReadOptionalGuid(element, "seoReportId");
        Guid? geo = ReadOptionalGuid(element, "geoReportId");
        input = new StrategyDocumentInput(
            dossierId,
            version,
            budget,
            channels,
            offer,
            icp,
            market,
            seo,
            geo,
            paidPresent,
            socialPresent,
            connected);
        return true;
    }

    private static Guid? ReadOptionalGuid(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value)
            || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out var parsed)
            ? parsed
            : null;
    }

    private static bool TryReadReserve(JsonElement element, out StrategyPaidReserve? reserve)
    {
        reserve = null;
        if (element.ValueKind != JsonValueKind.Object
            || !TryReadString(element, "name", out var name)
            || name.Length == 0
            || !element.TryGetProperty("percent", out var percentElement)
            || !percentElement.TryGetDecimal(out var percent)
            || percent < 0
            || percent > 100)
        {
            return false;
        }

        reserve = new StrategyPaidReserve(name, percent);
        return true;
    }

    private static bool TryReadMarket(JsonElement parent, string name, out StrategyMarket market)
    {
        market = null!;
        if (!parent.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (!TryReadString(element, "country", out var country) || country.Length == 0)
        {
            return false;
        }

        string? city = null;
        if (element.TryGetProperty("city", out var cityElement)
            && cityElement.ValueKind == JsonValueKind.String)
        {
            city = cityElement.GetString();
        }

        market = new StrategyMarket(country, string.IsNullOrWhiteSpace(city) ? null : city.Trim());
        return true;
    }

    private static bool TryReadStringList(JsonElement parent, string name, out IReadOnlyList<string> values)
    {
        values = [];
        if (!parent.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        var list = new List<string>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            list.Add(item.GetString() ?? string.Empty);
        }

        values = list;
        return true;
    }

    private static bool TryReadString(JsonElement parent, string name, out string value)
    {
        value = string.Empty;
        if (!parent.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = (element.GetString() ?? string.Empty).Trim();
        return true;
    }

    private static bool TryReadBool(JsonElement parent, string name, out bool value)
    {
        value = false;
        if (!parent.TryGetProperty(name, out var element)
            || element.ValueKind is not JsonValueKind.True and not JsonValueKind.False)
        {
            return false;
        }

        value = element.ValueKind == JsonValueKind.True;
        return true;
    }
}
