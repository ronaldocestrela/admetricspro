namespace SocialPublishing.Application.Ideation;

/// <summary>
/// Saída da execução da ideação: o pacote persistido e o uso de tokens.
/// </summary>
/// <param name="PackId">Identificador do pacote <c>Proposed</c>.</param>
/// <param name="LanguageTokens">Tokens consumidos nas tentativas.</param>
public sealed record SocialIdeationRunResult(Guid PackId, int LanguageTokens);
