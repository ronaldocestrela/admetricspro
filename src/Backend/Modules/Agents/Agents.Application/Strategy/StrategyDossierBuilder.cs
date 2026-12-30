using Agents.Domain;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Strategy;

/// <summary>
/// Monta o pacote de entrada do estrategista a partir de DTOs. Não referencia repositório de Analytics, Social ou SiteIntelligence.
/// </summary>
public static class StrategyDossierBuilder
{
    /// <summary>
    /// Monta o pacote. Sem dossiê devolve <see cref="AgentsErrors.DossierNotFound"/>.
    /// Oferta ou ICP vazios devolvem <see cref="StrategyErrors.MissingOffer"/>.
    /// </summary>
    /// <param name="sources">Fontes já copiadas pelo host.</param>
    /// <returns>O pacote ou falha de negócio.</returns>
    public static Result<StrategyInputPackage> Build(StrategyInputSources sources)
    {
        ArgumentNullException.ThrowIfNull(sources);

        if (sources.Dossier is null)
        {
            return Result<StrategyInputPackage>.Failure(AgentsErrors.DossierNotFound);
        }

        if (string.IsNullOrWhiteSpace(sources.Dossier.Offer) || string.IsNullOrWhiteSpace(sources.Dossier.Icp))
        {
            return Result<StrategyInputPackage>.Failure(StrategyErrors.MissingOffer);
        }

        var gaps = new List<string>();
        if (sources.BrandVoice is null)
        {
            gaps.Add(StrategyGapCodes.BrandVoice);
        }

        AppendReportGaps(sources.Seo, StrategyGapCodes.SeoReport, StrategyGapCodes.SeoUnapproved, gaps);
        AppendReportGaps(sources.Geo, StrategyGapCodes.GeoReport, StrategyGapCodes.GeoUnapproved, gaps);

        if (!sources.HasPaidAccount || sources.PaidMetrics is null)
        {
            gaps.Add(StrategyGapCodes.PaidMetrics);
        }

        if (sources.SocialMetrics is null)
        {
            gaps.Add(StrategyGapCodes.SocialMetrics);
        }

        var paidMetrics = sources.HasPaidAccount ? sources.PaidMetrics : null;

        return Result<StrategyInputPackage>.Success(new StrategyInputPackage(
            sources.Dossier,
            sources.BrandVoice,
            sources.Seo,
            sources.Geo,
            sources.Connections,
            DateTime.SpecifyKind(sources.WindowStartUtc, DateTimeKind.Utc),
            DateTime.SpecifyKind(sources.WindowEndUtc, DateTimeKind.Utc),
            paidMetrics,
            sources.SocialMetrics,
            gaps));
    }

    private static void AppendReportGaps(
        StrategySiteReportSlice? report,
        string missingCode,
        string unapprovedCode,
        List<string> gaps)
    {
        if (report is null)
        {
            gaps.Add(missingCode);
            return;
        }

        if (!report.Approved)
        {
            gaps.Add(unapprovedCode);
        }
    }
}
