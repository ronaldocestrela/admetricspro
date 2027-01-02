using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Paid;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Paid;

/// <summary>
/// Gate de domínio do plano: teto, moeda, praça, URL, conexão e criativo.
/// </summary>
public static class PaidMediaPlanGate
{
    /// <summary>
    /// Avalia o plano contra o dossiê e as portas. Não chama rede de anúncio.
    /// </summary>
    /// <param name="plan">Plano já interpretado pela fábrica.</param>
    /// <param name="context">Dossiê, moeda, conexão e tetos.</param>
    /// <param name="creatives">Resolvedor de criativos.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sucesso ou o código <c>Paid.*</c> da recusa.</returns>
    public static async Task<Result> EvaluateAsync(
        PaidMediaPlan plan,
        PaidMediaPlanGateContext context,
        IPaidCreativeResolver creatives,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(creatives);
        cancellationToken.ThrowIfCancellationRequested();

        if (plan.StrategyProposalId == Guid.Empty)
        {
            return Result.Failure(PaidErrors.StrategyRequired);
        }

        var expectedNetwork = plan.Network;
        if (PaidAgentKinds.ConnectedPlatformOf(expectedNetwork) is null)
        {
            return Result.Failure(PaidErrors.PlanInvalid);
        }

        if (!string.Equals(plan.Currency, context.WorkspaceCurrency.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure(PaidErrors.PlanInvalid);
        }

        var hasReady = plan.Campaigns.Any(campaign => campaign.Status == PaidPlanItemStatus.ReadyToLaunch);
        if (hasReady && (!context.AccountConnected || !plan.Connected))
        {
            return Result.Failure(PaidErrors.AccountNotConnected);
        }

        if (context.DaysInMonth <= 0)
        {
            return Result.Failure(PaidErrors.PlanInvalid);
        }

        var launch = plan.ExtractLaunchBudget(context.DaysInMonth);
        var ceiling = PaidBudgetCeiling.MostRestrictive(context.DossierMonthlyCap, context.WorkspaceMonthlyCap);
        if (launch.Amount > ceiling)
        {
            return Result.Failure(PaidErrors.BudgetAboveCap);
        }

        if (!TryReadSiteHost(context.Dossier.SiteUrl, out var siteHost))
        {
            return Result.Failure(PaidErrors.PlanInvalid);
        }

        var allowlist = new HashSet<string>(
            context.Dossier.DestinationHostAllowlist,
            StringComparer.OrdinalIgnoreCase);

        foreach (var campaign in plan.Campaigns)
        {
            foreach (var adSet in campaign.AdSets)
            {
                if (!AudienceMatches(adSet, context.Dossier))
                {
                    return Result.Failure(PaidErrors.PlanInvalid);
                }

                foreach (var ad in adSet.Ads)
                {
                    if (!Uri.TryCreate(ad.DestinationUrl, UriKind.Absolute, out var uri)
                        || !HostAllowed(uri.Host, siteHost, allowlist))
                    {
                        return Result.Failure(PaidErrors.PlanInvalid);
                    }

                    var resolved = await creatives.ResolveAsync(context.WorkspaceId, ad.Creative, cancellationToken);
                    if (resolved.IsFailure)
                    {
                        return Result.Failure(PaidErrors.PlanInvalid);
                    }
                }
            }
        }

        return Result.Success();
    }

    private static bool AudienceMatches(PaidAdSetDraft adSet, ClientDossier dossier)
    {
        if (!string.Equals(adSet.Country, dossier.Market.Country, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(dossier.Market.City))
        {
            if (string.IsNullOrWhiteSpace(adSet.City)
                || !string.Equals(adSet.City, dossier.Market.City, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        if (adSet.RadiusKm is not null && string.IsNullOrWhiteSpace(adSet.City) && !string.IsNullOrWhiteSpace(dossier.Market.City))
        {
            return false;
        }

        return true;
    }

    private static bool HostAllowed(string host, string siteHost, HashSet<string> allowlist) =>
        string.Equals(host, siteHost, StringComparison.OrdinalIgnoreCase) || allowlist.Contains(host);

    private static bool TryReadSiteHost(string siteUrl, out string host)
    {
        host = string.Empty;
        if (!Uri.TryCreate(siteUrl, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host))
        {
            return false;
        }

        host = uri.Host;
        return true;
    }
}
