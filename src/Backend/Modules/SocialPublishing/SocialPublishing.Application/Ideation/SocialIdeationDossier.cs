using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;

namespace SocialPublishing.Application.Ideation;

/// <summary>
/// Pacote de entrada do agente de ideação, montado pelo host a partir da estratégia, do Brand Voice e do dossiê.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="BrandVoice">DNA de marca vigente.</param>
/// <param name="DossierForbiddenTerms">Termos proibidos do dossiê.</param>
/// <param name="RangeStart">Início inclusivo.</param>
/// <param name="RangeEnd">Fim inclusivo.</param>
/// <param name="TimeZoneId">Fuso IANA.</param>
/// <param name="PostsPerWeek">Teto semanal.</param>
/// <param name="ConnectedPlatforms">Redes orgânicas ativas.</param>
/// <param name="StrategyProposalId">Estratégia vigente.</param>
/// <param name="AllowedCitations">Chaves de citação aceitas.</param>
/// <param name="Offer">Oferta da estratégia.</param>
/// <param name="Icp">ICP da estratégia.</param>
/// <param name="Positioning">Posicionamento.</param>
/// <param name="PlanD30">Ações de 30 dias.</param>
/// <param name="PlanD60">Ações de 60 dias.</param>
/// <param name="PlanD90">Ações de 90 dias.</param>
/// <param name="MessageAttract">Mensagem de atração.</param>
/// <param name="MessageCapture">Mensagem de captura.</param>
/// <param name="MessageConvert">Mensagem de conversão.</param>
/// <param name="ApprovedHooks">Ganchos já aprovados no intervalo, para não repetir.</param>
public sealed record SocialIdeationDossier(
    Guid WorkspaceId,
    BrandVoiceProfile BrandVoice,
    IReadOnlyList<string> DossierForbiddenTerms,
    DateOnly RangeStart,
    DateOnly RangeEnd,
    string TimeZoneId,
    int PostsPerWeek,
    IReadOnlyList<OrganicPlatform> ConnectedPlatforms,
    Guid StrategyProposalId,
    IReadOnlySet<string> AllowedCitations,
    string Offer,
    string Icp,
    string Positioning,
    IReadOnlyList<string> PlanD30,
    IReadOnlyList<string> PlanD60,
    IReadOnlyList<string> PlanD90,
    string MessageAttract,
    string MessageCapture,
    string MessageConvert,
    IReadOnlyList<string> ApprovedHooks);
