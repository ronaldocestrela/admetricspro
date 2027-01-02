using System.Text.Json;
using Agents.Domain.Dossiers;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain.Paid;

/// <summary>
/// Documento do plano de mídia paga no schema <c>agents.paid-plan.v1</c>.
/// A fábrica devolve <see cref="Result{T}"/> e não lança para falha de contrato.
/// </summary>
public sealed class PaidMediaPlan
{
    /// <summary>
    /// Schema canônico do documento.
    /// </summary>
    public const string Schema = "agents.paid-plan.v1";

    private PaidMediaPlan(
        string payloadJson,
        Guid strategyProposalId,
        AcquisitionChannel network,
        PaidCampaignObjective objective,
        string currency,
        bool connected,
        IReadOnlyList<PaidCampaignDraft> campaigns)
    {
        PayloadJson = payloadJson;
        StrategyProposalId = strategyProposalId;
        Network = network;
        Objective = objective;
        Currency = currency;
        Connected = connected;
        Campaigns = campaigns;
    }

    /// <summary>
    /// JSON canônico aceito.
    /// </summary>
    public string PayloadJson { get; }

    /// <summary>
    /// Estratégia vigente citada pelo plano.
    /// </summary>
    public Guid StrategyProposalId { get; }

    /// <summary>
    /// Rede paga do plano.
    /// </summary>
    public AcquisitionChannel Network { get; }

    /// <summary>
    /// Objetivo fechado da campanha.
    /// </summary>
    public PaidCampaignObjective Objective { get; }

    /// <summary>
    /// Moeda ISO do plano, em maiúsculas.
    /// </summary>
    public string Currency { get; }

    /// <summary>
    /// Se o plano declara a conta da rede como conectada.
    /// </summary>
    public bool Connected { get; }

    /// <summary>
    /// Campanhas do plano, na ordem informada.
    /// </summary>
    public IReadOnlyList<PaidCampaignDraft> Campaigns { get; }

    /// <summary>
    /// Interpreta o JSON e devolve o plano ou falha de contrato.
    /// </summary>
    /// <param name="payloadJson">JSON candidato.</param>
    /// <returns>O plano, <see cref="PaidErrors.StrategyRequired"/> ou <see cref="PaidErrors.PlanInvalid"/>.</returns>
    public static Result<PaidMediaPlan> Create(string? payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return Result<PaidMediaPlan>.Failure(PaidErrors.PlanInvalid);
        }

        var trimmed = payloadJson.Trim();
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(trimmed);
        }
        catch (JsonException)
        {
            return Result<PaidMediaPlan>.Failure(PaidErrors.PlanInvalid);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Result<PaidMediaPlan>.Failure(PaidErrors.PlanInvalid);
            }

            if (!TryReadString(root, "schema", out var schema) || schema != Schema)
            {
                return Result<PaidMediaPlan>.Failure(PaidErrors.PlanInvalid);
            }

            if (!TryReadGuid(root, "strategyProposalId", out var strategyProposalId)
                || strategyProposalId == Guid.Empty)
            {
                return Result<PaidMediaPlan>.Failure(PaidErrors.StrategyRequired);
            }

            if (!TryReadString(root, "network", out var networkName)
                || !Enum.TryParse(networkName, ignoreCase: false, out AcquisitionChannel network)
                || PaidAgentKinds.ConnectedPlatformOf(network) is null)
            {
                return Result<PaidMediaPlan>.Failure(PaidErrors.PlanInvalid);
            }

            if (!TryReadString(root, "objective", out var objectiveName)
                || !Enum.TryParse(objectiveName, ignoreCase: false, out PaidCampaignObjective objective)
                || !Enum.IsDefined(objective))
            {
                return Result<PaidMediaPlan>.Failure(PaidErrors.PlanInvalid);
            }

            if (!TryReadString(root, "currency", out var currencyRaw))
            {
                return Result<PaidMediaPlan>.Failure(PaidErrors.PlanInvalid);
            }

            var currency = currencyRaw.Trim().ToUpperInvariant();
            if (currency.Length != 3 || currency.Any(ch => ch is < 'A' or > 'Z'))
            {
                return Result<PaidMediaPlan>.Failure(PaidErrors.PlanInvalid);
            }

            if (!root.TryGetProperty("connected", out var connectedElement)
                || connectedElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                return Result<PaidMediaPlan>.Failure(PaidErrors.PlanInvalid);
            }

            if (!root.TryGetProperty("campaigns", out var campaignsElement)
                || campaignsElement.ValueKind != JsonValueKind.Array
                || campaignsElement.GetArrayLength() == 0)
            {
                return Result<PaidMediaPlan>.Failure(PaidErrors.PlanInvalid);
            }

            var campaigns = new List<PaidCampaignDraft>();
            var seen = new HashSet<Guid>();
            foreach (var campaignElement in campaignsElement.EnumerateArray())
            {
                var campaign = ReadCampaign(campaignElement, seen);
                if (campaign.IsFailure)
                {
                    return Result<PaidMediaPlan>.Failure(campaign.Error);
                }

                campaigns.Add(campaign.Value);
            }

            return Result<PaidMediaPlan>.Success(new PaidMediaPlan(
                trimmed,
                strategyProposalId,
                network,
                objective,
                currency,
                connectedElement.GetBoolean(),
                campaigns));
        }
    }

    /// <summary>
    /// Soma a verba dos itens <see cref="PaidPlanItemStatus.ReadyToLaunch"/>.
    /// Itens <see cref="PaidPlanItemStatus.RecommendationOnly"/> e <see cref="PaidPlanItemStatus.Draft"/> ficam de fora.
    /// </summary>
    /// <param name="days">Dias do intervalo. Precisa ser positivo.</param>
    /// <returns>A verba de lançamento.</returns>
    public PaidLaunchBudget ExtractLaunchBudget(int days)
    {
        var ready = Campaigns.Where(campaign => campaign.Status == PaidPlanItemStatus.ReadyToLaunch).ToArray();
        var daily = ready.Sum(campaign => campaign.DailyBudget);
        var amount = days > 0 ? daily * days : 0m;
        return new PaidLaunchBudget(amount, Currency, days, ready.Select(campaign => campaign.Id).ToArray());
    }

    private static Result<PaidCampaignDraft> ReadCampaign(JsonElement element, HashSet<Guid> seen)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !TryReadGuid(element, "id", out var id)
            || id == Guid.Empty
            || !seen.Add(id)
            || !TryReadName(element, "name", out var name)
            || !TryReadString(element, "status", out var statusName)
            || !Enum.TryParse(statusName, ignoreCase: false, out PaidPlanItemStatus status)
            || !Enum.IsDefined(status)
            || !TryReadDecimal(element, "dailyBudget", out var dailyBudget)
            || dailyBudget <= 0
            || !element.TryGetProperty("adSets", out var adSetsElement)
            || adSetsElement.ValueKind != JsonValueKind.Array
            || adSetsElement.GetArrayLength() == 0)
        {
            return Result<PaidCampaignDraft>.Failure(PaidErrors.PlanInvalid);
        }

        var adSets = new List<PaidAdSetDraft>();
        foreach (var adSetElement in adSetsElement.EnumerateArray())
        {
            var adSet = ReadAdSet(adSetElement, seen);
            if (adSet.IsFailure)
            {
                return Result<PaidCampaignDraft>.Failure(adSet.Error);
            }

            adSets.Add(adSet.Value);
        }

        return Result<PaidCampaignDraft>.Success(new PaidCampaignDraft(id, name, status, dailyBudget, adSets));
    }

    private static Result<PaidAdSetDraft> ReadAdSet(JsonElement element, HashSet<Guid> seen)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !TryReadGuid(element, "id", out var id)
            || id == Guid.Empty
            || !seen.Add(id)
            || !TryReadName(element, "name", out var name)
            || !TryReadInt(element, "ageMin", out var ageMin)
            || !TryReadInt(element, "ageMax", out var ageMax)
            || ageMin < PaidMediaPlanLimits.MinAge
            || ageMax > PaidMediaPlanLimits.MaxAge
            || ageMin > ageMax
            || !TryReadString(element, "country", out var country)
            || string.IsNullOrWhiteSpace(country)
            || !element.TryGetProperty("ads", out var adsElement)
            || adsElement.ValueKind != JsonValueKind.Array
            || adsElement.GetArrayLength() == 0)
        {
            return Result<PaidAdSetDraft>.Failure(PaidErrors.PlanInvalid);
        }

        string? city = null;
        if (element.TryGetProperty("city", out var cityElement)
            && cityElement.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined)
        {
            if (cityElement.ValueKind != JsonValueKind.String)
            {
                return Result<PaidAdSetDraft>.Failure(PaidErrors.PlanInvalid);
            }

            city = cityElement.GetString()?.Trim();
            if (string.IsNullOrEmpty(city))
            {
                city = null;
            }
        }

        decimal? radiusKm = null;
        if (element.TryGetProperty("radiusKm", out var radiusElement)
            && radiusElement.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined)
        {
            if (!TryGetDecimal(radiusElement, out var radius) || radius <= 0)
            {
                return Result<PaidAdSetDraft>.Failure(PaidErrors.PlanInvalid);
            }

            radiusKm = radius;
        }

        if (!TryReadInterests(element, out var interests))
        {
            return Result<PaidAdSetDraft>.Failure(PaidErrors.PlanInvalid);
        }

        var ads = new List<PaidAdDraft>();
        foreach (var adElement in adsElement.EnumerateArray())
        {
            var ad = ReadAd(adElement, seen);
            if (ad.IsFailure)
            {
                return Result<PaidAdSetDraft>.Failure(ad.Error);
            }

            ads.Add(ad.Value);
        }

        return Result<PaidAdSetDraft>.Success(new PaidAdSetDraft(
            id,
            name,
            ageMin,
            ageMax,
            country.Trim(),
            city,
            radiusKm,
            interests,
            ads));
    }

    private static Result<PaidAdDraft> ReadAd(JsonElement element, HashSet<Guid> seen)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !TryReadGuid(element, "id", out var id)
            || id == Guid.Empty
            || !seen.Add(id)
            || !TryReadName(element, "name", out var name)
            || !TryReadString(element, "destinationUrl", out var destinationUrl)
            || !TryReadCreative(element, out var creative))
        {
            return Result<PaidAdDraft>.Failure(PaidErrors.PlanInvalid);
        }

        var trimmedUrl = destinationUrl.Trim();
        if (trimmedUrl.Length == 0
            || trimmedUrl.Length > PaidMediaPlanLimits.MaxDestinationUrlLength
            || !Uri.TryCreate(trimmedUrl, UriKind.Absolute, out var uri)
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrEmpty(uri.Host))
        {
            return Result<PaidAdDraft>.Failure(PaidErrors.PlanInvalid);
        }

        return Result<PaidAdDraft>.Success(new PaidAdDraft(id, name, trimmedUrl, creative));
    }

    private static bool TryReadCreative(JsonElement ad, out PaidCreativeReference creative)
    {
        creative = null!;
        if (!ad.TryGetProperty("creative", out var element) || element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (!TryReadString(element, "kind", out var kindName)
            || !Enum.TryParse(kindName, ignoreCase: false, out PaidCreativeKind kind)
            || !Enum.IsDefined(kind)
            || !TryReadGuid(element, "id", out var id)
            || id == Guid.Empty)
        {
            return false;
        }

        creative = new PaidCreativeReference(kind, id);
        return true;
    }

    private static bool TryReadInterests(JsonElement adSet, out IReadOnlyList<string> interests)
    {
        interests = [];
        if (!adSet.TryGetProperty("interests", out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        if (element.GetArrayLength() > PaidMediaPlanLimits.MaxInterests)
        {
            return false;
        }

        var list = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            var value = item.GetString()?.Trim() ?? string.Empty;
            if (value.Length == 0 || value.Length > PaidMediaPlanLimits.MaxInterestLength || !seen.Add(value))
            {
                return false;
            }

            list.Add(value);
        }

        interests = list;
        return true;
    }

    private static bool TryReadName(JsonElement element, string property, out string name)
    {
        name = string.Empty;
        if (!TryReadString(element, property, out var raw))
        {
            return false;
        }

        var trimmed = raw.Trim();
        if (trimmed.Length == 0 || trimmed.Length > PaidMediaPlanLimits.MaxNameLength)
        {
            return false;
        }

        name = trimmed;
        return true;
    }

    private static bool TryReadString(JsonElement element, string property, out string value)
    {
        value = string.Empty;
        if (!element.TryGetProperty(property, out var field) || field.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = field.GetString() ?? string.Empty;
        return true;
    }

    private static bool TryReadGuid(JsonElement element, string property, out Guid value)
    {
        value = Guid.Empty;
        return TryReadString(element, property, out var raw) && Guid.TryParse(raw, out value);
    }

    private static bool TryReadInt(JsonElement element, string property, out int value)
    {
        value = 0;
        return element.TryGetProperty(property, out var field)
            && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt32(out value);
    }

    private static bool TryReadDecimal(JsonElement element, string property, out decimal value)
    {
        value = 0;
        return element.TryGetProperty(property, out var field) && TryGetDecimal(field, out value);
    }

    private static bool TryGetDecimal(JsonElement field, out decimal value)
    {
        value = 0;
        return field.ValueKind == JsonValueKind.Number && field.TryGetDecimal(out value);
    }
}
