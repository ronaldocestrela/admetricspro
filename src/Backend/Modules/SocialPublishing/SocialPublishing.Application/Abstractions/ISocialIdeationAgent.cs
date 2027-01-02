using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Ideation;

namespace SocialPublishing.Application.Abstractions;

/// <summary>
/// Porta do agente de social media que propõe um pacote de ideias alinhado à estratégia.
/// </summary>
public interface ISocialIdeationAgent
{
    /// <summary>
    /// Pede ao modelo um JSON de ideias. A correção, quando houver, reenvia o erro do gate.
    /// </summary>
    /// <param name="dossier">Entrada montada pelo host, sem token e sem HTML.</param>
    /// <param name="correctionHint">Erro da primeira recusa, ou nulo na primeira tentativa.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>JSON candidato e tokens, ou falha do provedor.</returns>
    Task<Result<SocialIdeationAgentResult>> ProposeAsync(
        SocialIdeationDossier dossier,
        string? correctionHint,
        CancellationToken cancellationToken = default);
}
