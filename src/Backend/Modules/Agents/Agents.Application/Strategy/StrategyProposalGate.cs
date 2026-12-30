using Agents.Application.Abstractions;
using Agents.Application.Proposals;
using Agents.Domain;
using Agents.Domain.Strategy;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Strategy;

/// <summary>
/// Gate da proposta <c>Strategist</c>: schema, orçamento, canais, termos proibidos, conexão e baseline.
/// Os códigos <c>Strategy.*</c> descrevem a recusa; a corrida grava <c>Agents.ProposalInvalid</c> na segunda falha.
/// </summary>
public sealed class StrategyProposalGate : IProposalGate
{
    /// <inheritdoc />
    public Task<Result<ProposalDocument>> EvaluateAsync(
        string payloadJson,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var created = DigitalStrategyDocument.Create(payloadJson);
        if (created.IsFailure)
        {
            return Task.FromResult(Result<ProposalDocument>.Failure(created.Error));
        }

        var document = created.Value;
        var business = EvaluateBusinessRules(document);
        if (business.IsFailure)
        {
            return Task.FromResult(Result<ProposalDocument>.Failure(business.Error));
        }

        return Task.FromResult(Result<ProposalDocument>.Success(new ProposalDocument(document.PayloadJson)));
    }

    private static Result EvaluateBusinessRules(DigitalStrategyDocument document)
    {
        if (string.IsNullOrWhiteSpace(document.Offer) || string.IsNullOrWhiteSpace(document.Icp))
        {
            return Result.Failure(StrategyErrors.MissingOffer);
        }

        var dossierChannels = new HashSet<string>(document.Input.Channels, StringComparer.Ordinal);
        foreach (var item in document.ChannelMix)
        {
            if (!dossierChannels.Contains(item.Channel))
            {
                return Result.Failure(StrategyErrors.ChannelNotInDossier);
            }

            if (!item.Connected && item.Active)
            {
                return Result.Failure(AgentsErrors.ProposalInvalid);
            }
        }

        foreach (var channel in document.Input.Channels)
        {
            if (document.ChannelMix.All(item => item.Channel != channel))
            {
                return Result.Failure(AgentsErrors.ProposalInvalid);
            }
        }

        foreach (var hypothesis in document.Hypotheses)
        {
            if (!dossierChannels.Contains(hypothesis.Channel))
            {
                return Result.Failure(StrategyErrors.ChannelNotInDossier);
            }
        }

        var paidSum = document.ChannelMix
            .Where(item => item.Role is StrategyChannelRole.Paid or StrategyChannelRole.Both)
            .Sum(item => item.PaidSharePercent ?? 0);
        var expected = 100m - (document.PaidReserve?.Percent ?? 0);
        if (paidSum > 100m || paidSum != expected)
        {
            return Result.Failure(StrategyErrors.BudgetMismatch);
        }

        if (!string.Equals(document.Market.Country, document.Input.Market.Country, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure(AgentsErrors.ProposalInvalid);
        }

        if (!string.IsNullOrWhiteSpace(document.Input.Market.City)
            && !string.Equals(document.Market.City, document.Input.Market.City, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure(AgentsErrors.ProposalInvalid);
        }

        if (!document.Input.PaidMetricsPresent && !document.Input.SocialMetricsPresent
            && document.Kpis.Any(kpi => kpi.Baseline is not null))
        {
            return Result.Failure(AgentsErrors.ProposalInvalid);
        }

        var haystack = string.Join(
            ' ',
            document.Positioning,
            document.Offer,
            document.Icp,
            document.Messages.Attract,
            document.Messages.Capture,
            document.Messages.Convert,
            string.Join(' ', document.Plan.D30.Concat(document.Plan.D60).Concat(document.Plan.D90).Select(item => item.Action)),
            string.Join(' ', document.Hypotheses.Select(item => item.Statement)));
        foreach (var term in document.ForbiddenTermsSnapshot)
        {
            if (!string.IsNullOrWhiteSpace(term)
                && haystack.Contains(term.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return Result.Failure(StrategyErrors.ForbiddenClaim);
            }
        }

        return Result.Success();
    }
}
