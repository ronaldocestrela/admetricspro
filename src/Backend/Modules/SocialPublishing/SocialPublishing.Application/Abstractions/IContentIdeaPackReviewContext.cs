using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;

namespace SocialPublishing.Application.Abstractions;

/// <summary>
/// Recorte de Brand Voice, dossiê, redes e citações usado na revisão do pacote.
/// </summary>
/// <param name="BrandVoice">DNA de marca do workspace.</param>
/// <param name="DossierForbiddenTerms">Termos proibidos do dossiê vigente.</param>
/// <param name="ConnectedPlatforms">Redes com conexão orgânica ativa.</param>
/// <param name="AllowedCitations">Chaves de citação da estratégia vigente.</param>
public sealed record ContentIdeaPackReviewDossier(
    BrandVoiceProfile BrandVoice,
    IReadOnlyList<string> DossierForbiddenTerms,
    IReadOnlySet<OrganicPlatform> ConnectedPlatforms,
    IReadOnlySet<string> AllowedCitations);

/// <summary>
/// Porta do host para recarregar o contexto de revisão sem o SocialPublishing ler Agents.
/// </summary>
public interface IContentIdeaPackReviewContext
{
    /// <summary>
    /// Monta o dossiê de revisão do pacote.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="strategyProposalId">Estratégia citada pelo pacote.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Dossiê ou falha de negócio.</returns>
    Task<Result<ContentIdeaPackReviewDossier>> LoadAsync(
        Guid workspaceId,
        Guid strategyProposalId,
        CancellationToken cancellationToken = default);
}
