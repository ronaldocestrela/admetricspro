using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;

namespace SiteIntelligence.Domain.Reports;

/// <summary>
/// Relatório de SEO ou GEO de um workspace. Lista vazia de achados é válida quando o site está limpo.
/// </summary>
public sealed class SiteReport : AggregateRoot<Guid>
{
    private readonly List<SiteFinding> _findings;
    private readonly List<SiteReportAction> _actions;
    private readonly List<string> _warnings;

    private SiteReport(
        Guid id,
        Guid workspaceId,
        SiteReportKind kind,
        Guid? runId,
        SiteReportStatus status,
        int pagesCrawled,
        bool crawlRan,
        IReadOnlyList<SiteFinding> findings,
        DateTime createdAtUtc,
        SiteSpeedStatus speedStatus,
        SiteSpeedNotMeasuredReason speedReason,
        double? lcpMilliseconds,
        double? inpMilliseconds,
        double? cls)
        : base(id)
    {
        WorkspaceId = workspaceId;
        Kind = kind;
        RunId = runId;
        Status = status;
        PagesCrawled = pagesCrawled;
        CrawlRan = crawlRan;
        _findings = [.. findings];
        _actions = [];
        _warnings = [];
        CreatedAtUtc = createdAtUtc;
        SpeedStatus = speedStatus;
        SpeedReason = speedReason;
        LcpMilliseconds = lcpMilliseconds;
        InpMilliseconds = inpMilliseconds;
        Cls = cls;
    }

    private SiteReport()
        : base(Guid.Empty)
    {
        _findings = [];
        _actions = [];
        _warnings = [];
        CreatedAtUtc = DateTime.UtcNow;
        Status = SiteReportStatus.Recorded;
        SpeedStatus = SiteSpeedStatus.NotMeasured;
        SpeedReason = SiteSpeedNotMeasuredReason.MissingApiKey;
    }

    /// <summary>
    /// Obtém o identificador do workspace.
    /// </summary>
    public Guid WorkspaceId { get; private set; }

    /// <summary>
    /// Obtém o tipo do relatório.
    /// </summary>
    public SiteReportKind Kind { get; private set; }

    /// <summary>
    /// Obtém a corrida que originou o relatório. Nulo nos relatórios da fundação sem corrida.
    /// </summary>
    public Guid? RunId { get; private set; }

    /// <summary>
    /// Obtém a situação do relatório em relação à proposta.
    /// </summary>
    public SiteReportStatus Status { get; private set; }

    /// <summary>
    /// Obtém a quantidade de páginas coletadas. Zero só é válido quando o crawl ainda não rodou.
    /// </summary>
    public int PagesCrawled { get; private set; }

    /// <summary>
    /// Indica se a coleta do site já ocorreu para este relatório.
    /// </summary>
    public bool CrawlRan { get; private set; }

    /// <summary>
    /// Obtém o instante UTC de criação do relatório.
    /// </summary>
    public DateTime CreatedAtUtc { get; private set; }

    /// <summary>
    /// Obtém os achados do relatório. A lista vazia representa site limpo.
    /// </summary>
    public IReadOnlyList<SiteFinding> Findings => _findings;

    /// <summary>
    /// Obtém o estado da seção de velocidade.
    /// </summary>
    public SiteSpeedStatus SpeedStatus { get; private set; }

    /// <summary>
    /// Obtém o motivo quando a velocidade não foi medida.
    /// </summary>
    public SiteSpeedNotMeasuredReason SpeedReason { get; private set; }

    /// <summary>
    /// Obtém o LCP em milissegundos quando a seção foi medida.
    /// </summary>
    public double? LcpMilliseconds { get; private set; }

    /// <summary>
    /// Obtém o INP em milissegundos quando a seção foi medida.
    /// </summary>
    public double? InpMilliseconds { get; private set; }

    /// <summary>
    /// Obtém o CLS quando a seção foi medida.
    /// </summary>
    public double? Cls { get; private set; }

    /// <summary>
    /// Obtém o sumário da síntese, ou nulo quando a síntese não está disponível.
    /// </summary>
    public string? Summary { get; private set; }

    /// <summary>
    /// Obtém as ações da síntese. A lista não acrescenta achado.
    /// </summary>
    public IReadOnlyList<SiteReportAction> Actions => _actions;

    /// <summary>
    /// Obtém os códigos de aviso do relatório, inclusive <c>Site.SummaryUnavailable</c>.
    /// </summary>
    public IReadOnlyList<string> Warnings => _warnings;

    /// <summary>
    /// Obtém os tokens de linguagem liquidados pela síntese. Zero quando o modelo não rodou.
    /// </summary>
    public int SynthesisLanguageTokens { get; private set; }

    /// <summary>
    /// Obtém a chave do PDF no bucket de relatórios. Nulo enquanto o objeto ainda não foi gravado.
    /// </summary>
    public string? PdfObjectKey { get; private set; }

    /// <summary>
    /// Cria um relatório válido ou devolve falha de workspace ou de contrato.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="kind">Tipo do relatório: SEO ou GEO.</param>
    /// <param name="pagesCrawled">Quantidade de páginas coletadas.</param>
    /// <param name="crawlRan">Verdadeiro quando a coleta já ocorreu.</param>
    /// <param name="findings">Achados já validados. Nulo equivale a lista vazia.</param>
    /// <param name="speedStatus">Estado da seção de velocidade.</param>
    /// <param name="speedReason">Motivo quando a velocidade não foi medida.</param>
    /// <param name="lcpMilliseconds">LCP em milissegundos, quando medido.</param>
    /// <param name="inpMilliseconds">INP em milissegundos, quando medido.</param>
    /// <param name="cls">CLS, quando medido.</param>
    /// <returns>
    /// O relatório criado, <see cref="SiteIntelligenceErrors.WorkspaceRequired"/> ou <see cref="SiteIntelligenceErrors.ReportInvalid"/>.
    /// </returns>
    public static Result<SiteReport> Create(
        Guid workspaceId,
        SiteReportKind kind,
        int pagesCrawled,
        bool crawlRan,
        IReadOnlyList<SiteFinding>? findings,
        SiteSpeedStatus speedStatus = SiteSpeedStatus.NotMeasured,
        SiteSpeedNotMeasuredReason speedReason = SiteSpeedNotMeasuredReason.MissingApiKey,
        double? lcpMilliseconds = null,
        double? inpMilliseconds = null,
        double? cls = null) =>
        CreateCore(
            workspaceId,
            kind,
            runId: null,
            pagesCrawled,
            crawlRan,
            findings,
            speedStatus,
            speedReason,
            lcpMilliseconds,
            inpMilliseconds,
            cls);

    /// <summary>
    /// Cria um relatório ligado a uma corrida da plataforma.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="kind">Tipo do relatório: SEO ou GEO.</param>
    /// <param name="runId">Identificador da corrida. Vazio falha.</param>
    /// <param name="pagesCrawled">Quantidade de páginas coletadas.</param>
    /// <param name="crawlRan">Verdadeiro quando a coleta já ocorreu.</param>
    /// <param name="findings">Achados já validados. Nulo equivale a lista vazia.</param>
    /// <param name="speedStatus">Estado da seção de velocidade.</param>
    /// <param name="speedReason">Motivo quando a velocidade não foi medida.</param>
    /// <param name="lcpMilliseconds">LCP em milissegundos, quando medido.</param>
    /// <param name="inpMilliseconds">INP em milissegundos, quando medido.</param>
    /// <param name="cls">CLS, quando medido.</param>
    /// <returns>
    /// O relatório criado, <see cref="SiteIntelligenceErrors.WorkspaceRequired"/> ou <see cref="SiteIntelligenceErrors.ReportInvalid"/>.
    /// </returns>
    public static Result<SiteReport> Create(
        Guid workspaceId,
        SiteReportKind kind,
        Guid runId,
        int pagesCrawled,
        bool crawlRan,
        IReadOnlyList<SiteFinding>? findings,
        SiteSpeedStatus speedStatus = SiteSpeedStatus.NotMeasured,
        SiteSpeedNotMeasuredReason speedReason = SiteSpeedNotMeasuredReason.MissingApiKey,
        double? lcpMilliseconds = null,
        double? inpMilliseconds = null,
        double? cls = null)
    {
        if (runId == Guid.Empty)
        {
            return Result<SiteReport>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        return CreateCore(
            workspaceId,
            kind,
            runId,
            pagesCrawled,
            crawlRan,
            findings,
            speedStatus,
            speedReason,
            lcpMilliseconds,
            inpMilliseconds,
            cls);
    }

    /// <summary>
    /// Grava a síntese sobre os achados já calculados. Não cria achado novo.
    /// </summary>
    /// <param name="summary">Sumário redigido. Obrigatório, até o teto.</param>
    /// <param name="actions">Ações já validadas. Nulo equivale a lista vazia.</param>
    /// <param name="languageTokens">Tokens reportados pelo provedor. Negativo falha.</param>
    /// <returns>Sucesso ou <see cref="SiteIntelligenceErrors.ReportInvalid"/>.</returns>
    public Result ApplySynthesis(
        string? summary,
        IReadOnlyList<SiteReportAction>? actions,
        int languageTokens)
    {
        var normalizedSummary = summary?.Trim() ?? string.Empty;
        if (normalizedSummary.Length == 0 || normalizedSummary.Length > SiteIntelligenceLimits.MaxSummaryLength)
        {
            return Result.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        if (languageTokens < 0)
        {
            return Result.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        var items = actions ?? [];
        if (items.Any(action => action is null))
        {
            return Result.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        var findingCodes = _findings.Select(finding => finding.Code).ToHashSet(StringComparer.Ordinal);
        if (items.Any(action => !findingCodes.Contains(action.FindingCode)))
        {
            return Result.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        Summary = normalizedSummary;
        _actions.Clear();
        _actions.AddRange(items);
        _warnings.RemoveAll(code => code == SiteIntelligenceErrors.SummaryUnavailable.Code);
        SynthesisLanguageTokens = Math.Min(languageTokens, SiteIntelligenceLimits.MaxSynthesisLanguageTokens);
        return Result.Success();
    }

    /// <summary>
    /// Marca a síntese como indisponível e conserva os achados determinísticos.
    /// </summary>
    /// <param name="languageTokens">Tokens já consumidos, se o provedor os reportou. Negativo falha.</param>
    /// <returns>Sucesso ou <see cref="SiteIntelligenceErrors.ReportInvalid"/>.</returns>
    public Result MarkSummaryUnavailable(int languageTokens = 0)
    {
        if (languageTokens < 0)
        {
            return Result.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        Summary = null;
        _actions.Clear();
        if (!_warnings.Contains(SiteIntelligenceErrors.SummaryUnavailable.Code, StringComparer.Ordinal))
        {
            _warnings.Add(SiteIntelligenceErrors.SummaryUnavailable.Code);
        }

        SynthesisLanguageTokens = Math.Min(languageTokens, SiteIntelligenceLimits.MaxSynthesisLanguageTokens);
        return Result.Success();
    }

    /// <summary>
    /// Grava a chave do PDF depois do put no object storage.
    /// </summary>
    /// <param name="objectKey">Chave relativa no bucket de relatórios. Vazia falha.</param>
    /// <returns>Sucesso ou <see cref="SiteIntelligenceErrors.ReportInvalid"/>.</returns>
    public Result AssignPdfObjectKey(string? objectKey)
    {
        var normalized = objectKey?.Trim() ?? string.Empty;
        if (normalized.Length == 0 || normalized.Length > SiteIntelligenceLimits.MaxPdfObjectKeyLength)
        {
            return Result.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        PdfObjectKey = normalized;
        return Result.Success();
    }

    /// <summary>
    /// Marca o relatório como ligado à proposta aceita pelo gate.
    /// </summary>
    /// <returns>Sucesso, ou <see cref="SiteIntelligenceErrors.ReportInvalid"/> se o status não for <see cref="SiteReportStatus.Recorded"/>.</returns>
    public Result MarkLinked()
    {
        if (Status != SiteReportStatus.Recorded)
        {
            return Result.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        Status = SiteReportStatus.Linked;
        return Result.Success();
    }

    /// <summary>
    /// Descarta o relatório quando a proposta não foi materializada.
    /// </summary>
    /// <returns>Sucesso, ou <see cref="SiteIntelligenceErrors.ReportInvalid"/> se o status não for <see cref="SiteReportStatus.Recorded"/>.</returns>
    public Result MarkDiscarded()
    {
        if (Status != SiteReportStatus.Recorded)
        {
            return Result.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        Status = SiteReportStatus.Discarded;
        return Result.Success();
    }

    private static Result<SiteReport> CreateCore(
        Guid workspaceId,
        SiteReportKind kind,
        Guid? runId,
        int pagesCrawled,
        bool crawlRan,
        IReadOnlyList<SiteFinding>? findings,
        SiteSpeedStatus speedStatus,
        SiteSpeedNotMeasuredReason speedReason,
        double? lcpMilliseconds,
        double? inpMilliseconds,
        double? cls)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<SiteReport>.Failure(SiteIntelligenceErrors.WorkspaceRequired);
        }

        if (!Enum.IsDefined(kind))
        {
            return Result<SiteReport>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        if (pagesCrawled < 0)
        {
            return Result<SiteReport>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        if (crawlRan && pagesCrawled < 1)
        {
            return Result<SiteReport>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        if (!Enum.IsDefined(speedStatus) || !Enum.IsDefined(speedReason))
        {
            return Result<SiteReport>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        var items = findings ?? [];
        if (items.Any(finding => finding is null))
        {
            return Result<SiteReport>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        return Result<SiteReport>.Success(new SiteReport(
            Guid.NewGuid(),
            workspaceId,
            kind,
            runId,
            SiteReportStatus.Recorded,
            pagesCrawled,
            crawlRan,
            items,
            DateTime.UtcNow,
            speedStatus,
            speedReason,
            lcpMilliseconds,
            inpMilliseconds,
            cls));
    }
}
