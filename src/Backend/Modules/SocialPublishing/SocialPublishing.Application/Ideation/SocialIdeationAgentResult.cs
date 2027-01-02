namespace SocialPublishing.Application.Ideation;

/// <summary>
/// Resposta bruta do agente de ideação, ainda sujeita ao gate de domínio.
/// </summary>
/// <param name="PayloadJson">JSON candidato do pacote.</param>
/// <param name="LanguageTokens">Tokens reportados pelo provedor, ou estimativa mínima.</param>
public sealed record SocialIdeationAgentResult(string PayloadJson, int LanguageTokens);
