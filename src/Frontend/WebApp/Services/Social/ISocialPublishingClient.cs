using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Brand.DTOs;
using SocialPublishing.Application.Connections.Commands.CompleteOrganicAuthorization;
using SocialPublishing.Application.Connections.DTOs;
using SocialPublishing.Application.Approvals.DTOs;
using SocialPublishing.Application.Connections.Queries.StartOrganicAuthorization;
using SocialPublishing.Application.Ideation;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Application.Planning.DTOs;
using SocialPublishing.Application.Posts.DTOs;
using SocialPublishing.Application.Traction.DTOs;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;

namespace WebApp.Services.Social;

/// <summary>
/// Contrato do cliente HTTP fortemente tipado para publicação orgânica (conexões OAuth, calendário e copilot).
/// </summary>
public interface ISocialPublishingClient
{
    /// <summary>
    /// Lista conexões orgânicas de um workspace sem expor segredos.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Metadados das conexões ou falha semântica.</returns>
    Task<Result<IReadOnlyList<OrganicConnectionSummaryDto>>> ListConnectionsAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Inicia o fluxo OAuth orgânico e retorna a URL de consentimento da rede.
    /// </summary>
    /// <param name="workspaceId">Workspace que receberá a conexão.</param>
    /// <param name="platform">Rede orgânica alvo.</param>
    /// <param name="redirectUri">URI de retorno absoluta registrada no app da rede.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>URL de autorização e state anti-CSRF.</returns>
    Task<Result<StartOrganicAuthorizationResponse>> StartAuthorizationAsync(
        Guid workspaceId,
        OrganicPlatform platform,
        string redirectUri,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Conclui o callback OAuth orgânico após consentimento do usuário na rede.
    /// </summary>
    /// <param name="workspaceId">Workspace alvo da conexão.</param>
    /// <param name="code">Código de autorização.</param>
    /// <param name="state">State anti-CSRF emitido no authorize.</param>
    /// <param name="redirectUri">URI de retorno idêntica à usada no authorize.</param>
    /// <param name="providerError">Erro retornado pelo provedor, se houver.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Metadados da conexão persistida (sem tokens).</returns>
    Task<Result<CompleteOrganicAuthorizationResponse>> CompleteAuthorizationAsync(
        Guid workspaceId,
        string code,
        string state,
        string redirectUri,
        string? providerError = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revoga localmente uma conexão orgânica do workspace.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="connectionId">Identificador da conexão.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Resultado da operação.</returns>
    Task<Result> RevokeConnectionAsync(
        Guid workspaceId,
        Guid connectionId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista posts orgânicos agendados em um intervalo UTC para alimentar o calendário.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="fromUtc">Limite inferior UTC inclusivo.</param>
    /// <param name="toUtc">Limite superior UTC inclusivo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Posts no intervalo ou falha semântica.</returns>
    Task<Result<IReadOnlyList<OrganicPostDto>>> ListPostsAsync(
        Guid workspaceId,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reagenda um post orgânico para um novo instante UTC.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="postId">Identificador do post.</param>
    /// <param name="scheduledAtUtc">Novo horário em UTC.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Post atualizado ou falha de negócio.</returns>
    Task<Result<OrganicPostDto>> RescheduleAsync(
        Guid workspaceId,
        Guid postId,
        DateTime scheduledAtUtc,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Envia um post orgânico em rascunho ou com alterações solicitadas para aprovação interna.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="postId">Identificador do post.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Post em <see cref="OrganicPostStatus.PendingApproval"/> ou falha de negócio.</returns>
    Task<Result<OrganicPostDto>> SubmitForApprovalAsync(
        Guid workspaceId,
        Guid postId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atualiza a legenda de um post em <see cref="OrganicPostStatus.Draft"/> ou <see cref="OrganicPostStatus.ChangesRequested"/>.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="postId">Identificador do post.</param>
    /// <param name="caption">Nova legenda.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Post atualizado ou falha de negócio.</returns>
    Task<Result<OrganicPostDto>> ReviseCaptionAsync(
        Guid workspaceId,
        Guid postId,
        string caption,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Aprova um post orgânico em revisão interna.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="postId">Identificador do post.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Post em <see cref="OrganicPostStatus.Approved"/> ou falha de negócio.</returns>
    Task<Result<OrganicPostDto>> ApprovePostAsync(
        Guid workspaceId,
        Guid postId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Agenda um post aprovado e registra job pendente na outbox de publicação.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="postId">Identificador do post.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Post em <see cref="OrganicPostStatus.Scheduled"/> ou falha de negócio.</returns>
    Task<Result<OrganicPostDto>> SchedulePostAsync(
        Guid workspaceId,
        Guid postId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gera imagem de feed para post aprovado via Gemini Nano Banana.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="postId">Identificador do post.</param>
    /// <param name="direction">Direcionamento visual opcional.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Post com mídia anexada ou falha de negócio.</returns>
    Task<Result<OrganicPostDto>> GeneratePostImageAsync(
        Guid workspaceId,
        Guid postId,
        string? direction = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém o binário de uma mídia do post para prévia na interface.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="postId">Identificador do post.</param>
    /// <param name="assetId">Identificador do ativo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>MIME e conteúdo Base64, ou falha de negócio.</returns>
    Task<Result<OrganicPostMediaContentDto>> GetPostMediaContentAsync(
        Guid workspaceId,
        Guid postId,
        Guid assetId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Emite link compartilhável de aprovação orgânica (token em claro só nesta resposta).
    /// </summary>
    /// <param name="workspaceId">Workspace do pacote.</param>
    /// <param name="expiresAtUtc">Expiração do link em UTC.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task<Result<ApprovalLinkCreatedDto>> CreateApprovalLinkAsync(
        Guid workspaceId,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém o DNA de marca persistido para o workspace.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Perfil de voz de marca ou ausência.</returns>
    Task<Result<BrandVoiceDto>> GetBrandVoiceAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Cria ou atualiza o DNA de marca do workspace.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="tone">Tom de voz.</param>
    /// <param name="persona">Persona da marca.</param>
    /// <param name="mandatoryLinks">Links absolutos obrigatórios.</param>
    /// <param name="forbiddenTerms">Termos proibidos.</param>
    /// <param name="emojiPolicy">Política de emojis.</param>
    /// <param name="hashtagLimit">Teto de hashtags.</param>
    /// <param name="authorityWeight">Peso do pilar Autoridade.</param>
    /// <param name="saleWeight">Peso do pilar Venda.</param>
    /// <param name="connectionWeight">Peso do pilar Conexão.</param>
    /// <param name="socialProofWeight">Peso do pilar Prova social.</param>
    /// <param name="languageCode">Código de idioma.</param>
    /// <param name="businessSummary">Resumo do negócio do cliente.</param>
    /// <param name="targetAudience">Público-alvo.</param>
    /// <param name="mainOffer">Oferta principal.</param>
    /// <param name="differentiators">Diferenciais competitivos.</param>
    /// <param name="primaryColor">Cor primária da identidade visual.</param>
    /// <param name="secondaryColor">Cor secundária.</param>
    /// <param name="accentColor">Cor de destaque.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Perfil persistido ou falha de validação.</returns>
    Task<Result<BrandVoiceDto>> UpsertBrandVoiceAsync(
        Guid workspaceId,
        string tone,
        string persona,
        IReadOnlyList<string> mandatoryLinks,
        IReadOnlyList<string> forbiddenTerms,
        EmojiPolicy emojiPolicy,
        int hashtagLimit,
        int authorityWeight,
        int saleWeight,
        int connectionWeight,
        int socialProofWeight,
        string languageCode,
        string? businessSummary = null,
        string? targetAudience = null,
        string? mainOffer = null,
        string? differentiators = null,
        string? primaryColor = null,
        string? secondaryColor = null,
        string? accentColor = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Envia ou substitui a logo do cliente no Brand Voice.
    /// </summary>
    /// <param name="workspaceId">Workspace do cliente.</param>
    /// <param name="fileName">Nome do arquivo.</param>
    /// <param name="contentType">MIME declarado.</param>
    /// <param name="content">Conteúdo da imagem.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Perfil atualizado.</returns>
    Task<Result<BrandVoiceDto>> UploadBrandVoiceLogoAsync(
        Guid workspaceId,
        string fileName,
        string contentType,
        Stream content,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove a logo do cliente do Brand Voice.
    /// </summary>
    /// <param name="workspaceId">Workspace do cliente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Perfil atualizado.</returns>
    Task<Result<BrandVoiceDto>> DeleteBrandVoiceLogoAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém a logo do cliente como data URL para prévia na UI.
    /// </summary>
    /// <param name="workspaceId">Workspace do cliente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Data URL (<c>data:image/...;base64,...</c>) ou falha.</returns>
    Task<Result<string>> GetBrandVoiceLogoDataUrlAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Materializa um plano editorial em posts orgânicos em rascunho.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="rangeStart">Data inicial inclusiva.</param>
    /// <param name="rangeEnd">Data final inclusiva.</param>
    /// <param name="timeZoneId">Identificador IANA do fuso.</param>
    /// <param name="postsPerWeek">Posts por semana (1–7).</param>
    /// <param name="seed">Semente determinística do planner.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Posts criados e slots que falharam.</returns>
    Task<Result<GeneratedPlanDto>> GeneratePlanAsync(
        Guid workspaceId,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        string timeZoneId,
        int postsPerWeek,
        int seed,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista sugestões de impulsionamento por tração orgânica do workspace.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sugestões persistidas ou falha semântica.</returns>
    Task<Result<IReadOnlyList<PaidBoostSuggestionDto>>> ListBoostSuggestionsAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Aceita uma sugestão e solicita rascunho pausado de anúncio pago.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="suggestionId">Identificador da sugestão.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sugestão atualizada ou erro propagado.</returns>
    Task<Result<PaidBoostSuggestionDto>> AcceptBoostSuggestionAsync(
        Guid workspaceId,
        Guid suggestionId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Dispensa uma sugestão de impulsionamento sem criar rascunho.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="suggestionId">Identificador da sugestão.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sugestão dispensada ou falha de negócio.</returns>
    Task<Result<PaidBoostSuggestionDto>> DismissBoostSuggestionAsync(
        Guid workspaceId,
        Guid suggestionId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Enfileira a ideação e acompanha a corrida até o pacote ficar disponível.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="rangeStart">Início inclusivo.</param>
    /// <param name="rangeEnd">Fim inclusivo.</param>
    /// <param name="timeZoneId">Fuso IANA.</param>
    /// <param name="postsPerWeek">Teto semanal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Pacote proposto ou falha estável, inclusive <c>Social.StrategyRequired</c>.</returns>
    Task<Result<ContentIdeaPackDto>> GenerateIdeaPackAsync(
        Guid workspaceId,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        string timeZoneId,
        int postsPerWeek,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista pacotes do workspace cujo intervalo cruza a janela civil.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="from">Início inclusivo.</param>
    /// <param name="to">Fim inclusivo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Pacotes no intervalo ou falha semântica.</returns>
    Task<Result<IReadOnlyList<ContentIdeaPackDto>>> ListIdeaPacksAsync(
        Guid workspaceId,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lê um pacote pelo identificador.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="packId">Identificador do pacote.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Pacote e ideias ou falha semântica.</returns>
    Task<Result<ContentIdeaPackDto>> GetIdeaPackAsync(
        Guid workspaceId,
        Guid packId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lê o pacote originado por uma corrida.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="runId">Corrida de origem.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Pacote ou falha semântica.</returns>
    Task<Result<ContentIdeaPackDto>> GetIdeaPackByRunAsync(
        Guid workspaceId,
        Guid runId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revisa gancho, ângulo, CTA, roteiro e direção visual de uma ideia.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="packId">Pacote alvo.</param>
    /// <param name="ideaId">Ideia alvo.</param>
    /// <param name="hook">Novo gancho.</param>
    /// <param name="angle">Novo ângulo.</param>
    /// <param name="cta">Novo CTA.</param>
    /// <param name="visualDirection">Nova direção visual.</param>
    /// <param name="scenes">Novo roteiro.</param>
    /// <param name="slides">Novos slides.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Status do pacote após a revisão.</returns>
    Task<Result<IdeaPackMutationDto>> ReviseIdeaAsync(
        Guid workspaceId,
        Guid packId,
        Guid ideaId,
        string hook,
        string angle,
        string cta,
        string? visualDirection,
        IReadOnlyList<ContentIdeaScene> scenes,
        IReadOnlyList<ContentIdeaSlide> slides,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Dropa uma ideia e revalida as quotas do pacote.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="packId">Pacote alvo.</param>
    /// <param name="ideaId">Ideia a dropar.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Status do pacote após o drop.</returns>
    Task<Result<IdeaPackMutationDto>> DropIdeaAsync(
        Guid workspaceId,
        Guid packId,
        Guid ideaId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Envia o pacote ao portal do cliente.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="packId">Pacote alvo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Status e token em claro quando um link novo foi emitido.</returns>
    Task<Result<IdeaPackSubmittedDto>> SubmitIdeaPackAsync(
        Guid workspaceId,
        Guid packId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Decide o pacote pela agência quando o portal está dispensado.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="packId">Pacote alvo.</param>
    /// <param name="decision">Aprovar, recusar ou pedir ajuste.</param>
    /// <param name="comment">Comentário obrigatório em recusa e ajuste.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Status do pacote após a decisão.</returns>
    Task<Result<IdeaPackMutationDto>> DecideIdeaPackAsync(
        Guid workspaceId,
        Guid packId,
        IdeaPackDecision decision,
        string? comment,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retenta a materialização de um pacote aprovado.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="packId">Pacote aprovado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Posts criados e falhas restantes.</returns>
    Task<Result<MaterializedIdeaPackDto>> MaterializeIdeaPackAsync(
        Guid workspaceId,
        Guid packId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gera vídeo para post aprovado de Reel, TikTok ou Story em vídeo.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="postId">Identificador do post.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Post com mídia anexada ou falha de negócio.</returns>
    Task<Result<OrganicPostDto>> GeneratePostVideoAsync(
        Guid workspaceId,
        Guid postId,
        CancellationToken cancellationToken = default);
}
