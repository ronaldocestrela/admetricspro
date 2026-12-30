namespace SiteIntelligence.Application.Seo;

/// <summary>
/// JSON da síntese ainda sem filtro de códigos e níveis.
/// </summary>
/// <param name="Summary">Sumário redigido pelo modelo.</param>
/// <param name="Actions">Ações citadas pelo modelo.</param>
/// <param name="LanguageTokens">Tokens reportados pelo provedor.</param>
public sealed record SeoReportSynthesisDraft(
    string? Summary,
    IReadOnlyList<SeoReportActionDraft> Actions,
    int LanguageTokens);
