using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Application.Proposals;
using Agents.Domain;
using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Domain.Reports;

namespace WebApi.AgentsRuns;

/// <summary>
/// Gate da proposta SEO: exige relatório existente, kind Seo e seção de indexação medida.
/// </summary>
public sealed class SeoProposalGate : IProposalGate
{
    private static readonly HashSet<string> IndexationCodes = new(StringComparer.Ordinal)
    {
        SeoFindingCodes.OfferNoIndex,
        SeoFindingCodes.CanonicalMissing,
        SeoFindingCodes.CanonicalOffHost,
        SeoFindingCodes.RobotsBlocksRoot,
    };

    private readonly ISiteReportRepository _reports;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="SeoProposalGate"/>.
    /// </summary>
    /// <param name="reports">Repositório dos relatórios no banco do tenant.</param>
    public SeoProposalGate(ISiteReportRepository reports)
    {
        _reports = reports ?? throw new ArgumentNullException(nameof(reports));
    }

    /// <inheritdoc />
    public async Task<Result<ProposalDocument>> EvaluateAsync(
        string payloadJson,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryReadReference(payloadJson, out var trimmed, out var reportId))
        {
            return Result<ProposalDocument>.Failure(AgentsErrors.ProposalInvalid);
        }

        var report = await _reports.GetByIdAsync(reportId, cancellationToken);
        if (report is null
            || report.Kind != SiteReportKind.Seo
            || report.Status == SiteReportStatus.Discarded
            || !HasIndexationSection(report))
        {
            return Result<ProposalDocument>.Failure(AgentsErrors.ProposalInvalid);
        }

        return Result<ProposalDocument>.Success(new ProposalDocument(trimmed));
    }

    private static bool TryReadReference(string payloadJson, out string trimmed, out Guid reportId)
    {
        trimmed = string.Empty;
        reportId = Guid.Empty;
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return false;
        }

        trimmed = payloadJson.Trim();
        try
        {
            using var document = JsonDocument.Parse(trimmed);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (!document.RootElement.TryGetProperty("schema", out var schema)
                || schema.ValueKind != JsonValueKind.String
                || schema.GetString() != HostAgentRunExecutor.ReportSchema)
            {
                return false;
            }

            if (!document.RootElement.TryGetProperty("kind", out var kind)
                || kind.ValueKind != JsonValueKind.String
                || kind.GetString() != nameof(SiteReportKind.Seo))
            {
                return false;
            }

            if (!document.RootElement.TryGetProperty("reportId", out var reportIdElement)
                || reportIdElement.ValueKind != JsonValueKind.String
                || !Guid.TryParse(reportIdElement.GetString(), out reportId)
                || reportId == Guid.Empty)
            {
                return false;
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool HasIndexationSection(SiteReport report)
    {
        var measured = report.CrawlRan && report.PagesCrawled >= 1;
        var hasIndexationFindings = report.Findings.Any(finding => IndexationCodes.Contains(finding.Code));
        return measured || hasIndexationFindings;
    }
}
