using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Jobs.Commands.AcceptEditorialPlanGeneration;
using SocialPublishing.Application.Jobs.Commands.AcceptGeneratePostImage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SocialPublishing.Application.Brand;
using SocialPublishing.Application.Brand.Commands.DeleteBrandVoiceLogo;
using SocialPublishing.Application.Brand.Commands.UploadBrandVoiceLogo;
using SocialPublishing.Application.Brand.Commands.UpsertBrandVoice;
using SocialPublishing.Application.Brand.DTOs;
using SocialPublishing.Application.Brand.Queries.GetBrandVoice;
using SocialPublishing.Application.Brand.Queries.GetBrandVoiceLogo;
using SocialPublishing.Application.Connections.Commands.CompleteOrganicAuthorization;
using SocialPublishing.Application.Connections.Commands.RevokeOrganicConnection;
using SocialPublishing.Application.Connections.DTOs;
using SocialPublishing.Application.Connections.Queries.ListOrganicConnections;
using SocialPublishing.Application.Connections.Queries.StartOrganicAuthorization;
using SocialPublishing.Application.Media.Commands.RegisterOrganicMedia;
using SocialPublishing.Application.Media.DTOs;
using SocialPublishing.Application.Options;
using SocialPublishing.Application.Planning.Commands.GenerateEditorialPlan;
using SocialPublishing.Application.Planning.DTOs;
using SocialPublishing.Application.Ideation;
using SocialPublishing.Application.Ideation.Commands.DropContentIdea;
using SocialPublishing.Application.Ideation.Commands.ReviseContentIdea;
using SocialPublishing.Application.Ideation.Commands.SubmitIdeaPack;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Application.Ideation.Queries.GetContentIdeaPack;
using SocialPublishing.Application.Ideation.Queries.GetContentIdeaPackByRun;
using SocialPublishing.Application.Ideation.Queries.ListContentIdeaPacks;
using SocialPublishing.Domain.Ideation;
using WebApi.Social;
using SocialPublishing.Application.Approvals.Commands.CreateApprovalLink;
using SocialPublishing.Application.Approvals.DTOs;
using SocialPublishing.Application.Posts.Commands.ApprovePost;
using SocialPublishing.Application.Posts.Commands.GeneratePostImage;
using SocialPublishing.Application.Posts.Commands.SchedulePost;
using SocialPublishing.Application.Posts.Commands.RejectPost;
using SocialPublishing.Application.Posts.Commands.ReschedulePost;
using SocialPublishing.Application.Posts.Commands.ReviseOrganicPostCaption;
using SocialPublishing.Application.Posts.Commands.SubmitPostForApproval;
using SocialPublishing.Application.Posts.DTOs;
using SocialPublishing.Application.Posts.Queries.GetOrganicPostMediaContent;
using SocialPublishing.Application.Posts.Queries.ListOrganicPosts;
using SocialPublishing.Application.Status.DTOs;
using SocialPublishing.Application.Status.Queries.GetSocialModuleStatus;
using SocialPublishing.Application.Traction.Commands.AcceptPaidBoostSuggestion;
using SocialPublishing.Application.Traction.Commands.DismissPaidBoostSuggestion;
using SocialPublishing.Application.Traction.DTOs;
using SocialPublishing.Application.Traction.Queries.ListPaidBoostSuggestions;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;
using Tenants.Application.Workspaces.Queries.GetWorkspaceById;

namespace WebApi.Controllers.v1;

/// <summary>
/// Controlador HTTP do bounded context Social Publishing (publicação orgânica e calendário).
/// </summary>
[Authorize(AuthenticationSchemes = "Tenant")]
[ApiController]
[Route("api/v1/social")]
public sealed class SocialController : ControllerBase
{
    private readonly ICommandBus _sender;
    private readonly OrganicMediaOptions _mediaOptions;
    private readonly IMessagingFeatureGate _messagingFeatureGate;
    private readonly SocialIdeationGenerationCoordinator _ideation;
    private readonly IdeaPackApprovalCoordinator _ideaPackApproval;
    private readonly PostImageGenerationCoordinator _postImage;
    private readonly PostVideoGenerationCoordinator _postVideo;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="SocialController"/>.
    /// </summary>
    /// <param name="sender">Mediador in-process ICommandBus.</param>
    /// <param name="mediaOptions">Limites de upload de mídia orgânica.</param>
    /// <param name="messagingFeatureGate">Feature flag de mensageria durável.</param>
    /// <param name="ideation">Coordenador do POST de pacote de ideias.</param>
    /// <param name="ideaPackApproval">Coordenador da decisão e materialização do pacote.</param>
    /// <param name="postImage">Coordenador da corrida de imagem de carrossel e Story.</param>
    /// <param name="postVideo">Coordenador da corrida de vídeo de Reel, TikTok e Story.</param>
    public SocialController(
        ICommandBus sender,
        IOptions<OrganicMediaOptions> mediaOptions,
        IMessagingFeatureGate messagingFeatureGate,
        SocialIdeationGenerationCoordinator ideation,
        IdeaPackApprovalCoordinator ideaPackApproval,
        PostImageGenerationCoordinator postImage,
        PostVideoGenerationCoordinator postVideo)
    {
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
        _mediaOptions = mediaOptions?.Value ?? throw new ArgumentNullException(nameof(mediaOptions));
        _messagingFeatureGate = messagingFeatureGate ?? throw new ArgumentNullException(nameof(messagingFeatureGate));
        _ideation = ideation ?? throw new ArgumentNullException(nameof(ideation));
        _ideaPackApproval = ideaPackApproval ?? throw new ArgumentNullException(nameof(ideaPackApproval));
        _postImage = postImage ?? throw new ArgumentNullException(nameof(postImage));
        _postVideo = postVideo ?? throw new ArgumentNullException(nameof(postVideo));
    }

    /// <summary>
    /// Obtém o resumo operacional do módulo (conexões orgânicas e posts agendados) para o workspace informado.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace cliente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Contagens agregadas ou falha de negócio/autorização.</returns>
    [HttpGet("status")]
    [EndpointSummary("Obtém o resumo operacional do módulo Social Publishing para um workspace")]
    [ProducesResponseType(typeof(Result<SocialModuleStatusDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<SocialModuleStatusDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<SocialModuleStatusDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<SocialModuleStatusDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<SocialModuleStatusDto>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Result<SocialModuleStatusDto>>> GetStatus(
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<SocialModuleStatusDto>.Failure(
                SocialPublishing.Domain.SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(workspaceResult),
                ErrorType.Unauthorized => Unauthorized(workspaceResult),
                _ => BadRequest(workspaceResult)
            };
        }

        var result = await _sender.SendAsync(new GetSocialModuleStatusQuery(workspaceId), cancellationToken);
        if (result.IsFailure)
        {
            return result.Error.Type switch
            {
                ErrorType.Unauthorized => Unauthorized(result),
                ErrorType.Forbidden => StatusCode(StatusCodes.Status403Forbidden, result),
                ErrorType.NotFound => NotFound(result),
                _ => BadRequest(result)
            };
        }

        return Ok(result);
    }

    /// <summary>
    /// Inicia o fluxo OAuth orgânico para Instagram, Facebook Page ou TikTok Content Posting.
    /// </summary>
    /// <param name="request">Workspace, plataforma e URI de retorno.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>URL de autorização e state anti-CSRF (sem segredos).</returns>
    [HttpPost("connections/authorize")]
    [EndpointSummary("Inicia autorização OAuth orgânica para uma rede social")]
    [ProducesResponseType(typeof(Result<StartOrganicAuthorizationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<StartOrganicAuthorizationResponse>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<StartOrganicAuthorizationResponse>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<StartOrganicAuthorizationResponse>>> AuthorizeOrganicConnection(
        [FromBody] StartOrganicAuthorizationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return BadRequest(Result<StartOrganicAuthorizationResponse>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(request.WorkspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(workspaceResult),
                ErrorType.Unauthorized => Unauthorized(workspaceResult),
                _ => BadRequest(workspaceResult)
            };
        }

        var result = await _sender.SendAsync(
            new StartOrganicAuthorizationQuery(request.WorkspaceId, request.Platform, request.RedirectUri),
            cancellationToken);

        return MapSocialConnectionResult(result);
    }

    /// <summary>
    /// Processa o callback OAuth orgânico, troca o código por tokens cifrados e persiste a conexão.
    /// </summary>
    /// <param name="request">Código, state e URI de retorno do provedor.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Metadados da conexão criada ou atualizada (sem tokens).</returns>
    [HttpPost("connections/callback")]
    [EndpointSummary("Conclui callback OAuth orgânico e grava conexão cifrada no cofre do tenant")]
    [ProducesResponseType(typeof(Result<CompleteOrganicAuthorizationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<CompleteOrganicAuthorizationResponse>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<CompleteOrganicAuthorizationResponse>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<CompleteOrganicAuthorizationResponse>>> CompleteOrganicAuthorization(
        [FromBody] CompleteOrganicAuthorizationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return BadRequest(Result<CompleteOrganicAuthorizationResponse>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(request.WorkspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(workspaceResult),
                ErrorType.Unauthorized => Unauthorized(workspaceResult),
                _ => BadRequest(workspaceResult)
            };
        }

        var result = await _sender.SendAsync(
            new CompleteOrganicAuthorizationCommand(
                request.WorkspaceId,
                request.Code,
                request.State,
                request.RedirectUri,
                request.ProviderError),
            cancellationToken);

        return MapSocialConnectionResult(result);
    }

    /// <summary>
    /// Lista conexões orgânicas de um workspace sem expor tokens.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Metadados das conexões ou falha de negócio/autorização.</returns>
    [HttpGet("connections")]
    [EndpointSummary("Lista conexões orgânicas de um workspace (sem segredos)")]
    [ProducesResponseType(typeof(Result<IReadOnlyList<OrganicConnectionSummaryDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<OrganicConnectionSummaryDto>>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<OrganicConnectionSummaryDto>>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<OrganicConnectionSummaryDto>>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<OrganicConnectionSummaryDto>>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Result<IReadOnlyList<OrganicConnectionSummaryDto>>>> ListOrganicConnections(
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<IReadOnlyList<OrganicConnectionSummaryDto>>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<IReadOnlyList<OrganicConnectionSummaryDto>>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<IReadOnlyList<OrganicConnectionSummaryDto>>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<IReadOnlyList<OrganicConnectionSummaryDto>>.Failure(workspaceResult.Error))
            };
        }

        var result = await _sender.SendAsync(new ListOrganicConnectionsQuery(workspaceId), cancellationToken);
        return MapSocialConnectionResult(result);
    }

    /// <summary>
    /// Revoga localmente uma conexão orgânica e invalida o ciphertext persistido.
    /// </summary>
    /// <param name="connectionId">Identificador da conexão.</param>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Resultado da operação.</returns>
    [HttpDelete("connections/{connectionId:guid}")]
    [EndpointSummary("Revoga conexão orgânica localmente (sem expor segredos)")]
    [ProducesResponseType(typeof(Result), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result>> RevokeOrganicConnection(
        Guid connectionId,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result.Failure(workspaceResult.Error)),
                _ => BadRequest(Result.Failure(workspaceResult.Error))
            };
        }

        var result = await _sender.SendAsync(new RevokeOrganicConnectionCommand(workspaceId, connectionId), cancellationToken);
        return MapSocialVoidResult(result);
    }

    /// <summary>
    /// Registra mídia orgânica (metadados no tenant DB, binário no object store).
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="format">Formato de publicação alvo.</param>
    /// <param name="file">Arquivo JPEG, PNG ou MP4.</param>
    /// <param name="carouselAnchorAssetId">Mídia âncora do carrossel, se aplicável.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Metadados do ativo registrado (sem binário).</returns>
    [HttpPost("media")]
    [RequestSizeLimit(110_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 110_000_000)]
    [EndpointSummary("Registra mídia orgânica com validação de proporção e MIME")]
    [ProducesResponseType(typeof(Result<OrganicMediaAssetDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(Result<OrganicMediaAssetDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<OrganicMediaAssetDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<OrganicMediaAssetDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<OrganicMediaAssetDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<OrganicMediaAssetDto>), StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(typeof(Result<OrganicMediaAssetDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<OrganicMediaAssetDto>>> RegisterMedia(
        [FromForm] Guid workspaceId,
        [FromForm] OrganicPostFormat format,
        IFormFile file,
        [FromForm] Guid? carouselAnchorAssetId = null,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<OrganicMediaAssetDto>.Failure(SocialErrors.WorkspaceRequired));
        }

        if (file is null || file.Length < 1)
        {
            return BadRequest(Result<OrganicMediaAssetDto>.Failure(
                Error.Validation("Social.MediaFileRequired", "O arquivo de mídia é obrigatório.")));
        }

        if (file.Length > _mediaOptions.MaxUploadBytes)
        {
            return StatusCode(
                StatusCodes.Status413PayloadTooLarge,
                Result<OrganicMediaAssetDto>.Failure(
                    Error.Validation("Social.MediaTooLarge", "O arquivo excede o tamanho máximo permitido.")));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<OrganicMediaAssetDto>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<OrganicMediaAssetDto>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<OrganicMediaAssetDto>.Failure(workspaceResult.Error))
            };
        }

        await using var stream = file.OpenReadStream();
        var result = await _sender.SendAsync(
            new RegisterOrganicMediaCommand(
                workspaceId,
                format,
                file.ContentType,
                stream,
                carouselAnchorAssetId),
            cancellationToken);

        return MapSocialMediaResult(result);
    }

    /// <summary>
    /// Cria ou atualiza o DNA de marca (Brand Voice) do workspace.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace cliente.</param>
    /// <param name="request">Tom, persona, links, termos, emoji e pesos de pilares.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Perfil persistido ou falha de validação.</returns>
    [HttpPut("brand-voice/{workspaceId:guid}")]
    [EndpointSummary("Cria ou atualiza o DNA de marca do workspace para o copiloto social")]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<BrandVoiceDto>>> UpsertBrandVoice(
        Guid workspaceId,
        [FromBody] UpsertBrandVoiceRequest request,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<BrandVoiceDto>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<BrandVoiceDto>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<BrandVoiceDto>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<BrandVoiceDto>.Failure(workspaceResult.Error))
            };
        }

        var result = await _sender.SendAsync(
            new UpsertBrandVoiceCommand(
                workspaceId,
                request.Tone,
                request.Persona,
                request.MandatoryLinks,
                request.ForbiddenTerms,
                request.EmojiPolicy,
                request.HashtagLimit,
                request.AuthorityWeight,
                request.SaleWeight,
                request.ConnectionWeight,
                request.SocialProofWeight,
                request.LanguageCode,
                request.BusinessSummary,
                request.TargetAudience,
                request.MainOffer,
                request.Differentiators,
                request.PrimaryColor,
                request.SecondaryColor,
                request.AccentColor),
            cancellationToken);

        return MapSocialConnectionResult(result);
    }

    /// <summary>
    /// Obtém o DNA de marca persistido para o workspace.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace cliente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Perfil de voz de marca ou ausência.</returns>
    [HttpGet("brand-voice/{workspaceId:guid}")]
    [EndpointSummary("Obtém o DNA de marca persistido do workspace")]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<BrandVoiceDto>>> GetBrandVoice(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<BrandVoiceDto>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<BrandVoiceDto>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<BrandVoiceDto>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<BrandVoiceDto>.Failure(workspaceResult.Error))
            };
        }

        var result = await _sender.SendAsync(new GetBrandVoiceQuery(workspaceId), cancellationToken);
        return MapSocialConnectionResult(result);
    }

    /// <summary>
    /// Envia ou substitui a logo do cliente para referência na geração de criativos.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace cliente.</param>
    /// <param name="file">Arquivo de imagem (PNG, JPEG ou WebP, até 2 MB).</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Perfil atualizado com indicador de logo.</returns>
    [HttpPost("brand-voice/{workspaceId:guid}/logo")]
    [RequestSizeLimit(BrandLogoAssetLimits.MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = BrandLogoAssetLimits.MaxUploadBytes)]
    [EndpointSummary("Envia logo do cliente para referência na geração de criativos sociais")]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<BrandVoiceDto>>> UploadBrandVoiceLogo(
        Guid workspaceId,
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<BrandVoiceDto>.Failure(SocialErrors.WorkspaceRequired));
        }

        if (file is null || file.Length < 1)
        {
            return BadRequest(Result<BrandVoiceDto>.Failure(
                Error.Validation("Social.BrandLogoFileRequired", "O arquivo da logo é obrigatório.")));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<BrandVoiceDto>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<BrandVoiceDto>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<BrandVoiceDto>.Failure(workspaceResult.Error))
            };
        }

        await using var stream = file.OpenReadStream();
        var result = await _sender.SendAsync(
            new UploadBrandVoiceLogoCommand(
                workspaceId,
                file.FileName,
                file.ContentType ?? "application/octet-stream",
                stream),
            cancellationToken);

        return MapSocialConnectionResult(result);
    }

    /// <summary>
    /// Remove a logo do cliente do Brand Voice.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace cliente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Perfil atualizado sem logo.</returns>
    [HttpDelete("brand-voice/{workspaceId:guid}/logo")]
    [EndpointSummary("Remove a logo do cliente do DNA de marca")]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<BrandVoiceDto>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Result<BrandVoiceDto>>> DeleteBrandVoiceLogo(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<BrandVoiceDto>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<BrandVoiceDto>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<BrandVoiceDto>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<BrandVoiceDto>.Failure(workspaceResult.Error))
            };
        }

        var result = await _sender.SendAsync(new DeleteBrandVoiceLogoCommand(workspaceId), cancellationToken);
        return MapSocialConnectionResult(result);
    }

    /// <summary>
    /// Obtém o conteúdo da logo do cliente para prévia autenticada.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace cliente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Arquivo de imagem.</returns>
    [HttpGet("brand-voice/{workspaceId:guid}/logo")]
    [EndpointSummary("Obtém a logo do cliente para prévia autenticada")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<BrandVoiceLogoContentDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<BrandVoiceLogoContentDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<BrandVoiceLogoContentDto>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBrandVoiceLogo(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<BrandVoiceLogoContentDto>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<BrandVoiceLogoContentDto>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<BrandVoiceLogoContentDto>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<BrandVoiceLogoContentDto>.Failure(workspaceResult.Error))
            };
        }

        var result = await _sender.SendAsync(new GetBrandVoiceLogoQuery(workspaceId), cancellationToken);
        if (result.IsFailure)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(result),
                ErrorType.Unauthorized => Unauthorized(result),
                ErrorType.Validation => UnprocessableEntity(result),
                _ => BadRequest(result)
            };
        }

        var bytes = Convert.FromBase64String(result.Value.ContentBase64);
        return File(bytes, result.Value.ContentType);
    }

    /// <summary>
    /// Materializa um plano editorial em posts orgânicos em Draft (copiloto).
    /// </summary>
    /// <param name="request">Intervalo, fuso, posts por semana e semente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Posts criados e slots que falharam.</returns>
    [HttpPost("plans:generate")]
    [EndpointSummary("Materializa cronograma editorial em rascunhos de posts orgânicos")]
    [ProducesResponseType(typeof(Result<GeneratedPlanDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<UserInitiatedJobDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<GeneratedPlanDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<GeneratedPlanDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<GeneratedPlanDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<GeneratedPlanDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<GeneratedPlanDto>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(Result<GeneratedPlanDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> GenerateEditorialPlan(
        [FromBody] GenerateEditorialPlanRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return BadRequest(Result<GeneratedPlanDto>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(request.WorkspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<GeneratedPlanDto>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<GeneratedPlanDto>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<GeneratedPlanDto>.Failure(workspaceResult.Error))
            };
        }

        if (_messagingFeatureGate.IsEnabled)
        {
            var accept = await _sender.SendAsync(
                new AcceptEditorialPlanGenerationCommand(
                    request.WorkspaceId,
                    request.RangeStart,
                    request.RangeEnd,
                    request.TimeZoneId,
                    request.PostsPerWeek,
                    request.Seed),
                cancellationToken);

            return MapUserInitiatedJobResult(accept);
        }

        var planResult = await _sender.SendAsync(
            new GenerateEditorialPlanCommand(
                request.WorkspaceId,
                request.RangeStart,
                request.RangeEnd,
                request.TimeZoneId,
                request.PostsPerWeek,
                request.Seed),
            cancellationToken);

        return MapEnvelopeToActionResult(planResult);
    }

    /// <summary>
    /// Enfileira a corrida de ideação e devolve o identificador da execução.
    /// </summary>
    /// <param name="request">Workspace, intervalo, fuso e teto semanal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Snapshot da corrida.</returns>
    [HttpPost("idea-packs:generate")]
    [EndpointSummary("Enfileira a geração de um pacote de ideias alinhado à estratégia vigente")]
    [ProducesResponseType(typeof(Result<IdeaPackGenerationAcceptedDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<IdeaPackGenerationAcceptedDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<IdeaPackGenerationAcceptedDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<IdeaPackGenerationAcceptedDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<IdeaPackGenerationAcceptedDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<IdeaPackGenerationAcceptedDto>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(Result<IdeaPackGenerationAcceptedDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> GenerateIdeaPack(
        [FromBody] GenerateIdeaPackRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return BadRequest(Result<IdeaPackGenerationAcceptedDto>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(request.WorkspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<IdeaPackGenerationAcceptedDto>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<IdeaPackGenerationAcceptedDto>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<IdeaPackGenerationAcceptedDto>.Failure(workspaceResult.Error))
            };
        }

        var result = await _ideation.GenerateAsync(
            request.WorkspaceId,
            request.RangeStart,
            request.RangeEnd,
            request.TimeZoneId,
            request.PostsPerWeek,
            cancellationToken);
        return MapEnvelopeToActionResult(result);
    }

    /// <summary>
    /// Lê um pacote de ideias pelo identificador.
    /// </summary>
    /// <param name="id">Identificador do pacote.</param>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Pacote e ideias.</returns>
    [HttpGet("idea-packs/{id:guid}")]
    [EndpointSummary("Lê um pacote de ideias de conteúdo")]
    [ProducesResponseType(typeof(Result<ContentIdeaPackDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<ContentIdeaPackDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<ContentIdeaPackDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<ContentIdeaPackDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<ContentIdeaPackDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<ContentIdeaPackDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<ContentIdeaPackDto>>> GetIdeaPack(
        Guid id,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        var result = await _sender.SendAsync(new GetContentIdeaPackQuery(workspaceId, id), cancellationToken);
        return MapSocialConnectionResult(result);
    }

    /// <summary>
    /// Lê o pacote originado por uma corrida ou lista pacotes do intervalo civil.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="runId">Corrida de origem. Quando informado, a rota devolve um único pacote.</param>
    /// <param name="from">Início inclusivo da janela civil, usado na listagem.</param>
    /// <param name="to">Fim inclusivo da janela civil, usado na listagem.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Pacote único ou lista de pacotes do intervalo.</returns>
    [HttpGet("idea-packs")]
    [EndpointSummary("Lê o pacote de uma corrida ou lista pacotes do workspace no intervalo")]
    [ProducesResponseType(typeof(Result<ContentIdeaPackDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<ContentIdeaPackDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<ContentIdeaPackDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<ContentIdeaPackDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<ContentIdeaPackDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<ContentIdeaPackDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<ContentIdeaPackDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> GetIdeaPackByRun(
        [FromQuery] Guid workspaceId,
        [FromQuery] Guid? runId,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        CancellationToken cancellationToken = default)
    {
        if (runId is Guid run && run != Guid.Empty)
        {
            var byRun = await _sender.SendAsync(new GetContentIdeaPackByRunQuery(workspaceId, run), cancellationToken);
            return MapSocialConnectionResult(byRun).Result!;
        }

        if (from is null || to is null)
        {
            return BadRequest(Result<IReadOnlyList<ContentIdeaPackDto>>.Failure(SocialErrors.PostsRangeInvalid));
        }

        var listed = await _sender.SendAsync(
            new ListContentIdeaPacksQuery(workspaceId, from.Value, to.Value),
            cancellationToken);
        return MapSocialConnectionResult(listed).Result!;
    }

    /// <summary>
    /// Revisa gancho, roteiro e direção visual de uma ideia.
    /// </summary>
    /// <param name="id">Pacote alvo.</param>
    /// <param name="ideaId">Ideia alvo.</param>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="request">Campos editáveis.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Status do pacote após a revisão.</returns>
    [HttpPost("idea-packs/{id:guid}/ideas/{ideaId:guid}:revise")]
    [EndpointSummary("Revisa gancho, roteiro e direção visual de uma ideia do pacote")]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<IdeaPackMutationDto>>> ReviseIdeaPackIdea(
        Guid id,
        Guid ideaId,
        [FromQuery] Guid workspaceId,
        [FromBody] ReviseContentIdeaRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            return BadRequest(Result<IdeaPackMutationDto>.Failure(SocialErrors.IdeaPackInvalid));
        }

        var result = await _sender.SendAsync(
            new ReviseContentIdeaCommand(
                workspaceId,
                id,
                ideaId,
                request.Hook,
                request.Angle,
                request.Cta,
                request.VisualDirection,
                request.Scenes,
                request.Slides),
            cancellationToken);
        return MapSocialConnectionResult(result);
    }

    /// <summary>
    /// Dropa uma ideia e revalida as quotas do pacote.
    /// </summary>
    /// <param name="id">Pacote alvo.</param>
    /// <param name="ideaId">Ideia a dropar.</param>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Status do pacote após o drop.</returns>
    [HttpPost("idea-packs/{id:guid}/ideas/{ideaId:guid}:drop")]
    [EndpointSummary("Dropa uma ideia do pacote e revalida as quotas restantes")]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<IdeaPackMutationDto>>> DropIdeaPackIdea(
        Guid id,
        Guid ideaId,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        var result = await _sender.SendAsync(new DropContentIdeaCommand(workspaceId, id, ideaId), cancellationToken);
        return MapSocialConnectionResult(result);
    }

    /// <summary>
    /// Envia o pacote ao portal do cliente.
    /// </summary>
    /// <param name="id">Pacote alvo.</param>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Status e, se um link novo foi emitido, o token em claro.</returns>
    [HttpPost("idea-packs/{id:guid}:submit")]
    [EndpointSummary("Envia o pacote de ideias ao portal de aprovação do cliente")]
    [ProducesResponseType(typeof(Result<IdeaPackSubmittedDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<IdeaPackSubmittedDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<IdeaPackSubmittedDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<IdeaPackSubmittedDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<IdeaPackSubmittedDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<IdeaPackSubmittedDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<IdeaPackSubmittedDto>>> SubmitIdeaPack(
        Guid id,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        var result = await _sender.SendAsync(new SubmitIdeaPackCommand(workspaceId, id), cancellationToken);
        return MapSocialConnectionResult(result);
    }

    /// <summary>
    /// Aprova o pacote quando o contrato do workspace dispensa o portal.
    /// </summary>
    /// <param name="id">Pacote alvo.</param>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Status do pacote após a aprovação.</returns>
    [HttpPost("idea-packs/{id:guid}:approve")]
    [EndpointSummary("Aprova o pacote de ideias quando o portal do cliente está dispensado")]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status422UnprocessableEntity)]
    public Task<ActionResult<Result<IdeaPackMutationDto>>> ApproveIdeaPack(
        Guid id,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default) =>
        DecideIdeaPackByAgency(id, workspaceId, IdeaPackDecision.Approve, null, cancellationToken);

    /// <summary>
    /// Recusa o pacote quando o contrato do workspace dispensa o portal.
    /// </summary>
    /// <param name="id">Pacote alvo.</param>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="request">Comentário obrigatório da recusa.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Status do pacote após a recusa.</returns>
    [HttpPost("idea-packs/{id:guid}:reject")]
    [EndpointSummary("Recusa o pacote de ideias quando o portal do cliente está dispensado")]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status422UnprocessableEntity)]
    public Task<ActionResult<Result<IdeaPackMutationDto>>> RejectIdeaPack(
        Guid id,
        [FromQuery] Guid workspaceId,
        [FromBody] IdeaPackDecisionRequest request,
        CancellationToken cancellationToken = default) =>
        DecideIdeaPackByAgency(id, workspaceId, IdeaPackDecision.Reject, request?.Comment, cancellationToken);

    /// <summary>
    /// Pede ajuste no pacote quando o contrato do workspace dispensa o portal.
    /// </summary>
    /// <param name="id">Pacote alvo.</param>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="request">Comentário obrigatório do pedido de ajuste.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Status do pacote após o pedido de ajuste.</returns>
    [HttpPost("idea-packs/{id:guid}:request-changes")]
    [EndpointSummary("Pede ajuste no pacote de ideias quando o portal do cliente está dispensado")]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<IdeaPackMutationDto>), StatusCodes.Status422UnprocessableEntity)]
    public Task<ActionResult<Result<IdeaPackMutationDto>>> RequestIdeaPackChanges(
        Guid id,
        [FromQuery] Guid workspaceId,
        [FromBody] IdeaPackDecisionRequest request,
        CancellationToken cancellationToken = default) =>
        DecideIdeaPackByAgency(id, workspaceId, IdeaPackDecision.RequestChanges, request?.Comment, cancellationToken);

    /// <summary>
    /// Retenta a materialização dos slots falhos de um pacote aprovado.
    /// </summary>
    /// <param name="id">Pacote aprovado.</param>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Posts criados e slots falhos.</returns>
    [HttpPost("idea-packs/{id:guid}:materialize")]
    [EndpointSummary("Materializa rascunhos a partir de um pacote de ideias aprovado")]
    [ProducesResponseType(typeof(Result<MaterializedIdeaPackDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<MaterializedIdeaPackDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<MaterializedIdeaPackDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<MaterializedIdeaPackDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<MaterializedIdeaPackDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<MaterializedIdeaPackDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<MaterializedIdeaPackDto>>> MaterializeIdeaPack(
        Guid id,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        var result = await _ideaPackApproval.MaterializeAsync(workspaceId, id, cancellationToken);
        return MapSocialConnectionResult(result);
    }

    /// <summary>
    /// Lista posts orgânicos agendados em um intervalo UTC para alimentar o calendário.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="from">Limite inferior UTC inclusivo.</param>
    /// <param name="to">Limite superior UTC inclusivo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Posts no intervalo.</returns>
    [HttpGet("posts")]
    [EndpointSummary("Lista posts orgânicos do workspace em intervalo de agendamento UTC")]
    [ProducesResponseType(typeof(Result<IReadOnlyList<OrganicPostDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<OrganicPostDto>>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<OrganicPostDto>>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<OrganicPostDto>>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<OrganicPostDto>>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<IReadOnlyList<OrganicPostDto>>>> ListOrganicPosts(
        [FromQuery] Guid workspaceId,
        [FromQuery] DateTime from,
        [FromQuery] DateTime to,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<IReadOnlyList<OrganicPostDto>>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<IReadOnlyList<OrganicPostDto>>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<IReadOnlyList<OrganicPostDto>>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<IReadOnlyList<OrganicPostDto>>.Failure(workspaceResult.Error))
            };
        }

        var result = await _sender.SendAsync(new ListOrganicPostsQuery(workspaceId, from, to), cancellationToken);
        return MapSocialConnectionResult(result);
    }

    /// <summary>
    /// Envia um post orgânico para aprovação interna.
    /// </summary>
    /// <param name="id">Identificador do post.</param>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Post atualizado ou falha de negócio.</returns>
    [HttpPost("posts/{id:guid}:submit")]
    [EndpointSummary("Envia post orgânico para aprovação interna")]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<OrganicPostDto>>> SubmitPostForApproval(
        Guid id,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        return await ExecutePostLifecycleCommandAsync(
            workspaceId,
            id,
            wsId => new SubmitPostForApprovalCommand(wsId, id),
            cancellationToken);
    }

    /// <summary>
    /// Gera imagem para post aprovado: feed legado, carrossel ou Story estático.
    /// </summary>
    /// <param name="id">Identificador do post.</param>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="body">Direcionamento visual opcional, usado só no feed legado sem ideia.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Post atualizado, job legado ou aceite da corrida de imagem.</returns>
    [HttpPost("posts/{id:guid}:generate-image")]
    [EndpointSummary("Gera imagem para post aprovado (feed, carrossel ou Story estático)")]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<UserInitiatedJobDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<PostImageGenerationAcceptedDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> GeneratePostImage(
        Guid id,
        [FromQuery] Guid workspaceId,
        [FromBody] GeneratePostImageRequest? body,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<OrganicPostDto>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<OrganicPostDto>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<OrganicPostDto>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<OrganicPostDto>.Failure(workspaceResult.Error))
            };
        }

        var loaded = await _postImage.LoadPostAsync(workspaceId, id, cancellationToken);
        if (loaded.IsFailure)
        {
            return MapEnvelopeToActionResult(Result<OrganicPostDto>.Failure(loaded.Error));
        }

        if (PostImageGenerationCoordinator.UsesAgentRun(loaded.Value.Format))
        {
            var accepted = await _postImage.GenerateAsync(workspaceId, id, cancellationToken);
            return MapEnvelopeToActionResult(accepted);
        }

        if (_messagingFeatureGate.IsEnabled)
        {
            var accept = await _sender.SendAsync(
                new AcceptGeneratePostImageCommand(workspaceId, id, body?.Direction),
                cancellationToken);

            return MapUserInitiatedJobResult(accept);
        }

        var imageCommandResult = await _sender.SendAsync(
            new GeneratePostImageCommand(workspaceId, id, body?.Direction),
            cancellationToken);

        return MapEnvelopeToActionResult(imageCommandResult);
    }

    /// <summary>
    /// Gera vídeo para post aprovado de Reel, TikTok ou Story em vídeo.
    /// </summary>
    /// <param name="id">Identificador do post.</param>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Aceite da corrida de vídeo.</returns>
    [HttpPost("posts/{id:guid}:generate-video")]
    [EndpointSummary("Gera vídeo para post aprovado (Reel, TikTok ou Story em vídeo)")]
    [ProducesResponseType(typeof(Result<PostVideoGenerationAcceptedDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<PostVideoGenerationAcceptedDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<PostVideoGenerationAcceptedDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<PostVideoGenerationAcceptedDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<PostVideoGenerationAcceptedDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<PostVideoGenerationAcceptedDto>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(Result<PostVideoGenerationAcceptedDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> GeneratePostVideo(
        Guid id,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<PostVideoGenerationAcceptedDto>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<PostVideoGenerationAcceptedDto>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<PostVideoGenerationAcceptedDto>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<PostVideoGenerationAcceptedDto>.Failure(workspaceResult.Error))
            };
        }

        var accepted = await _postVideo.GenerateAsync(workspaceId, id, cancellationToken);
        return MapEnvelopeToActionResult(accepted);
    }

    /// <summary>
    /// Devolve o binário da mídia anexada ao post para prévia autenticada.
    /// </summary>
    /// <param name="id">Identificador do post.</param>
    /// <param name="assetId">Identificador do ativo.</param>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Conteúdo em Base64 ou falha de negócio.</returns>
    [HttpGet("posts/{id:guid}/media/{assetId:guid}")]
    [EndpointSummary("Lê o conteúdo da mídia de um post orgânico")]
    [ProducesResponseType(typeof(Result<OrganicPostMediaContentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<OrganicPostMediaContentDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<OrganicPostMediaContentDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<OrganicPostMediaContentDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<OrganicPostMediaContentDto>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Result<OrganicPostMediaContentDto>>> GetPostMediaContent(
        Guid id,
        Guid assetId,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<OrganicPostMediaContentDto>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<OrganicPostMediaContentDto>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<OrganicPostMediaContentDto>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<OrganicPostMediaContentDto>.Failure(workspaceResult.Error))
            };
        }

        var result = await _sender.SendAsync(
            new GetOrganicPostMediaContentQuery(workspaceId, id, assetId),
            cancellationToken);
        return MapSocialConnectionResult(result);
    }

    /// <summary>
    /// Aprova um post orgânico em revisão interna.
    /// </summary>
    /// <param name="id">Identificador do post.</param>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Post atualizado ou falha de negócio.</returns>
    [HttpPost("posts/{id:guid}:approve")]
    [EndpointSummary("Aprova post orgânico em revisão interna")]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<OrganicPostDto>>> ApprovePost(
        Guid id,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        return await ExecutePostLifecycleCommandAsync(
            workspaceId,
            id,
            wsId => new ApprovePostCommand(wsId, id),
            cancellationToken);
    }

    /// <summary>
    /// Agenda um post aprovado e registra job pendente na outbox de publicação.
    /// </summary>
    /// <param name="id">Identificador do post.</param>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Post atualizado ou falha de negócio.</returns>
    [HttpPost("posts/{id:guid}:schedule")]
    [EndpointSummary("Agenda post aprovado e abre job na outbox")]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<OrganicPostDto>>> SchedulePost(
        Guid id,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        return await ExecutePostLifecycleCommandAsync(
            workspaceId,
            id,
            wsId => new SchedulePostCommand(wsId, id),
            cancellationToken);
    }

    /// <summary>
    /// Rejeita um post orgânico em revisão interna.
    /// </summary>
    /// <param name="id">Identificador do post.</param>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Post atualizado ou falha de negócio.</returns>
    [HttpPost("posts/{id:guid}:reject")]
    [EndpointSummary("Rejeita post orgânico em revisão interna")]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<OrganicPostDto>>> RejectPost(
        Guid id,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        return await ExecutePostLifecycleCommandAsync(
            workspaceId,
            id,
            wsId => new RejectPostCommand(wsId, id),
            cancellationToken);
    }

    /// <summary>
    /// Reagenda um post orgânico para um novo instante UTC.
    /// </summary>
    /// <param name="id">Identificador do post.</param>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="request">Novo horário em UTC.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Post atualizado ou falha de negócio.</returns>
    [HttpPost("posts/{id:guid}:reschedule")]
    [EndpointSummary("Reagenda post orgânico para novo horário UTC")]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<OrganicPostDto>>> ReschedulePost(
        Guid id,
        [FromQuery] Guid workspaceId,
        [FromBody] ReschedulePostRequest request,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<OrganicPostDto>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<OrganicPostDto>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<OrganicPostDto>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<OrganicPostDto>.Failure(workspaceResult.Error))
            };
        }

        var result = await _sender.SendAsync(
            new ReschedulePostCommand(workspaceId, id, request.ScheduledAtUtc),
            cancellationToken);
        return MapSocialConnectionResult(result);
    }

    /// <summary>
    /// Atualiza a legenda de um post orgânico editável (rascunho ou alterações solicitadas).
    /// </summary>
    /// <param name="id">Identificador do post.</param>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="request">Nova legenda.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Post atualizado ou falha de negócio.</returns>
    [HttpPost("posts/{id:guid}:revise-caption")]
    [EndpointSummary("Atualiza legenda de post orgânico em rascunho ou com alterações solicitadas")]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(Result<OrganicPostDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<OrganicPostDto>>> ReviseOrganicPostCaption(
        Guid id,
        [FromQuery] Guid workspaceId,
        [FromBody] ReviseOrganicPostCaptionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<OrganicPostDto>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<OrganicPostDto>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<OrganicPostDto>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<OrganicPostDto>.Failure(workspaceResult.Error))
            };
        }

        var result = await _sender.SendAsync(
            new ReviseOrganicPostCaptionCommand(workspaceId, id, request.Caption),
            cancellationToken);
        return MapSocialConnectionResult(result);
    }

    /// <summary>
    /// Emite um link compartilhável de aprovação orgânica para o workspace (token em claro só nesta resposta).
    /// </summary>
    /// <param name="request">Workspace e expiração UTC.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Token opaco, expiração e caminho relativo sugerido.</returns>
    [HttpPost("approval-links")]
    [EndpointSummary("Emite link compartilhável de aprovação orgânica")]
    [ProducesResponseType(typeof(Result<ApprovalLinkCreatedDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<ApprovalLinkCreatedDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<ApprovalLinkCreatedDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<ApprovalLinkCreatedDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<ApprovalLinkCreatedDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<ApprovalLinkCreatedDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<ApprovalLinkCreatedDto>>> CreateApprovalLink(
        [FromBody] CreateApprovalLinkApiRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return BadRequest(Result<ApprovalLinkCreatedDto>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(request.WorkspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<ApprovalLinkCreatedDto>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<ApprovalLinkCreatedDto>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<ApprovalLinkCreatedDto>.Failure(workspaceResult.Error))
            };
        }

        var result = await _sender.SendAsync(
            new CreateApprovalLinkCommand(request.WorkspaceId, request.ExpiresAtUtc),
            cancellationToken);
        return MapSocialConnectionResult(result);
    }

    /// <summary>
    /// Lista sugestões de impulsionamento por tração orgânica do workspace.
    /// </summary>
    /// <param name="workspaceId">Workspace filtrado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sugestões persistidas ou falha de negócio.</returns>
    [HttpGet("boost-suggestions")]
    [EndpointSummary("Lista sugestões de impulsionamento orgânico do workspace")]
    [ProducesResponseType(typeof(Result<IReadOnlyList<PaidBoostSuggestionDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<PaidBoostSuggestionDto>>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<PaidBoostSuggestionDto>>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<PaidBoostSuggestionDto>>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<PaidBoostSuggestionDto>>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Result<IReadOnlyList<PaidBoostSuggestionDto>>>> ListBoostSuggestions(
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteBoostSuggestionQueryAsync(workspaceId, cancellationToken);
    }

    /// <summary>
    /// Aceita uma sugestão de impulsionamento e solicita rascunho pausado de anúncio pago.
    /// </summary>
    /// <param name="id">Identificador da sugestão.</param>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sugestão atualizada ou falha propagada de Integrations.</returns>
    [HttpPost("boost-suggestions/{id:guid}:accept")]
    [EndpointSummary("Aceita sugestão de impulsionamento e cria rascunho pausado de anúncio")]
    [ProducesResponseType(typeof(Result<PaidBoostSuggestionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<PaidBoostSuggestionDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<PaidBoostSuggestionDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<PaidBoostSuggestionDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<PaidBoostSuggestionDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<PaidBoostSuggestionDto>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(Result<PaidBoostSuggestionDto>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Result<PaidBoostSuggestionDto>>> AcceptBoostSuggestion(
        Guid id,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteBoostSuggestionCommandAsync(
            workspaceId,
            id,
            wsId => new AcceptPaidBoostSuggestionCommand(wsId, id),
            cancellationToken);
    }

    /// <summary>
    /// Dispensa uma sugestão de impulsionamento sem criar rascunho de anúncio.
    /// </summary>
    /// <param name="id">Identificador da sugestão.</param>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sugestão dispensada ou falha de negócio.</returns>
    [HttpPost("boost-suggestions/{id:guid}:dismiss")]
    [EndpointSummary("Dispensa sugestão de impulsionamento orgânico")]
    [ProducesResponseType(typeof(Result<PaidBoostSuggestionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<PaidBoostSuggestionDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<PaidBoostSuggestionDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<PaidBoostSuggestionDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<PaidBoostSuggestionDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<PaidBoostSuggestionDto>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Result<PaidBoostSuggestionDto>>> DismissBoostSuggestion(
        Guid id,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteBoostSuggestionCommandAsync(
            workspaceId,
            id,
            wsId => new DismissPaidBoostSuggestionCommand(wsId, id),
            cancellationToken);
    }

    private async Task<ActionResult<Result<IReadOnlyList<PaidBoostSuggestionDto>>>> ExecuteBoostSuggestionQueryAsync(
        Guid workspaceId,
        CancellationToken cancellationToken)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<IReadOnlyList<PaidBoostSuggestionDto>>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<IReadOnlyList<PaidBoostSuggestionDto>>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<IReadOnlyList<PaidBoostSuggestionDto>>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<IReadOnlyList<PaidBoostSuggestionDto>>.Failure(workspaceResult.Error))
            };
        }

        var result = await _sender.SendAsync(new ListPaidBoostSuggestionsQuery(workspaceId), cancellationToken);
        return MapSocialConnectionResult(result);
    }

    private async Task<ActionResult<Result<PaidBoostSuggestionDto>>> ExecuteBoostSuggestionCommandAsync<TCommand>(
        Guid workspaceId,
        Guid suggestionId,
        Func<Guid, TCommand> commandFactory,
        CancellationToken cancellationToken)
        where TCommand : ICommand<PaidBoostSuggestionDto>
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<PaidBoostSuggestionDto>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<PaidBoostSuggestionDto>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<PaidBoostSuggestionDto>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<PaidBoostSuggestionDto>.Failure(workspaceResult.Error))
            };
        }

        var result = await _sender.SendAsync(commandFactory(workspaceId), cancellationToken);
        return MapSocialConnectionResult(result);
    }

    private async Task<ActionResult<Result<OrganicPostDto>>> ExecutePostLifecycleCommandAsync<TCommand>(
        Guid workspaceId,
        Guid postId,
        Func<Guid, TCommand> commandFactory,
        CancellationToken cancellationToken)
        where TCommand : ICommand<OrganicPostDto>
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<OrganicPostDto>.Failure(SocialErrors.WorkspaceRequired));
        }

        var workspaceResult = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspaceResult.IsFailure)
        {
            return workspaceResult.Error.Type switch
            {
                ErrorType.NotFound => NotFound(Result<OrganicPostDto>.Failure(workspaceResult.Error)),
                ErrorType.Unauthorized => Unauthorized(Result<OrganicPostDto>.Failure(workspaceResult.Error)),
                _ => BadRequest(Result<OrganicPostDto>.Failure(workspaceResult.Error))
            };
        }

        var result = await _sender.SendAsync(commandFactory(workspaceId), cancellationToken);
        return MapSocialConnectionResult(result);
    }

    private async Task<ActionResult<Result<IdeaPackMutationDto>>> DecideIdeaPackByAgency(
        Guid packId,
        Guid workspaceId,
        IdeaPackDecision decision,
        string? comment,
        CancellationToken cancellationToken)
    {
        var result = await _ideaPackApproval.DecideAgencyAsync(
            workspaceId,
            packId,
            decision,
            comment,
            cancellationToken);
        return MapSocialConnectionResult(result);
    }

    private ActionResult<Result<T>> MapSocialConnectionResult<T>(Result<T> result)
    {
        if (result.IsFailure)
        {
            return result.Error.Type switch
            {
                ErrorType.Unauthorized => Unauthorized(result),
                ErrorType.Forbidden => StatusCode(StatusCodes.Status403Forbidden, result),
                ErrorType.NotFound => NotFound(result),
                ErrorType.Validation => UnprocessableEntity(result),
                ErrorType.Conflict => Conflict(result),
                _ => BadRequest(result)
            };
        }

        return Ok(result);
    }

    private ActionResult MapUserInitiatedJobResult(Result<UserInitiatedJobDto> result) =>
        MapEnvelopeToActionResult(result);

    private ActionResult MapEnvelopeToActionResult<T>(Result<T> result)
    {
        if (result.IsFailure)
        {
            return result.Error.Type switch
            {
                ErrorType.Unauthorized => Unauthorized(result),
                ErrorType.Forbidden => StatusCode(StatusCodes.Status403Forbidden, result),
                ErrorType.NotFound => NotFound(result),
                ErrorType.Validation => UnprocessableEntity(result),
                ErrorType.Conflict => Conflict(result),
                _ => BadRequest(result)
            };
        }

        return Ok(result);
    }

    private ActionResult<Result> MapSocialVoidResult(Result result)
    {
        if (result.IsFailure)
        {
            return result.Error.Type switch
            {
                ErrorType.Unauthorized => Unauthorized(result),
                ErrorType.Forbidden => StatusCode(StatusCodes.Status403Forbidden, result),
                ErrorType.NotFound => NotFound(result),
                ErrorType.Validation => UnprocessableEntity(result),
                ErrorType.Conflict => Conflict(result),
                _ => BadRequest(result)
            };
        }

        return Ok(result);
    }

    private ActionResult<Result<T>> MapSocialMediaResult<T>(Result<T> result)
    {
        if (result.IsFailure)
        {
            return result.Error.Type switch
            {
                ErrorType.Unauthorized => Unauthorized(result),
                ErrorType.Forbidden => StatusCode(StatusCodes.Status403Forbidden, result),
                ErrorType.NotFound => NotFound(result),
                ErrorType.Validation => UnprocessableEntity(result),
                _ => BadRequest(result)
            };
        }

        return StatusCode(StatusCodes.Status201Created, result);
    }
}

/// <summary>
/// Corpo da requisição para iniciar autorização OAuth orgânica.
/// </summary>
/// <param name="WorkspaceId">Workspace que receberá a conexão.</param>
/// <param name="Platform">Rede orgânica alvo.</param>
/// <param name="RedirectUri">URI de retorno registrada no app da rede.</param>
public sealed record StartOrganicAuthorizationRequest(
    Guid WorkspaceId,
    OrganicPlatform Platform,
    string RedirectUri);

/// <summary>
/// Corpo da requisição de callback OAuth orgânico.
/// </summary>
/// <param name="WorkspaceId">Workspace alvo da conexão.</param>
/// <param name="Code">Código de autorização.</param>
/// <param name="State">State anti-CSRF emitido no authorize.</param>
/// <param name="RedirectUri">URI de retorno utilizada no fluxo.</param>
/// <param name="ProviderError">Erro retornado pelo provedor, se houver.</param>
public sealed record CompleteOrganicAuthorizationRequest(
    Guid WorkspaceId,
    string Code,
    string State,
    string RedirectUri,
    string? ProviderError = null);

/// <summary>
/// Corpo da requisição para upsert de Brand Voice.
/// </summary>
/// <param name="Tone">Tom de voz.</param>
/// <param name="Persona">Persona da marca.</param>
/// <param name="MandatoryLinks">Links absolutos obrigatórios.</param>
/// <param name="ForbiddenTerms">Termos proibidos.</param>
/// <param name="EmojiPolicy">Política de emojis.</param>
/// <param name="HashtagLimit">Teto de hashtags no perfil.</param>
/// <param name="AuthorityWeight">Peso do pilar Authority.</param>
/// <param name="SaleWeight">Peso do pilar Sale.</param>
/// <param name="ConnectionWeight">Peso do pilar Connection.</param>
/// <param name="SocialProofWeight">Peso do pilar SocialProof.</param>
/// <param name="LanguageCode">Código de idioma.</param>
/// <param name="BusinessSummary">Resumo do negócio do cliente.</param>
/// <param name="TargetAudience">Público-alvo.</param>
/// <param name="MainOffer">Oferta principal.</param>
/// <param name="Differentiators">Diferenciais.</param>
/// <param name="PrimaryColor">Cor primária.</param>
/// <param name="SecondaryColor">Cor secundária.</param>
/// <param name="AccentColor">Cor de destaque.</param>
public sealed record UpsertBrandVoiceRequest(
    string Tone,
    string Persona,
    IReadOnlyList<string> MandatoryLinks,
    IReadOnlyList<string> ForbiddenTerms,
    EmojiPolicy EmojiPolicy,
    int HashtagLimit,
    int AuthorityWeight,
    int SaleWeight,
    int ConnectionWeight,
    int SocialProofWeight,
    string LanguageCode = "pt-BR",
    string? BusinessSummary = null,
    string? TargetAudience = null,
    string? MainOffer = null,
    string? Differentiators = null,
    string? PrimaryColor = null,
    string? SecondaryColor = null,
    string? AccentColor = null);

/// <summary>
/// Corpo da requisição de reagendamento de post orgânico.
/// </summary>
/// <param name="ScheduledAtUtc">Novo horário agendado em UTC.</param>
public sealed record ReschedulePostRequest(DateTime ScheduledAtUtc);

/// <summary>
/// Corpo da requisição para revisão da legenda de um post orgânico.
/// </summary>
/// <param name="Caption">Nova legenda.</param>
public sealed record ReviseOrganicPostCaptionRequest(string Caption);

/// <summary>
/// Corpo da requisição para materializar um plano editorial.
/// </summary>
/// <param name="WorkspaceId">Workspace proprietário.</param>
/// <param name="RangeStart">Data inicial inclusiva.</param>
/// <param name="RangeEnd">Data final inclusiva.</param>
/// <param name="TimeZoneId">Identificador IANA do fuso do workspace.</param>
/// <param name="PostsPerWeek">Posts por semana (1–7).</param>
/// <param name="Seed">Semente determinística do planner.</param>
public sealed record GenerateEditorialPlanRequest(
    Guid WorkspaceId,
    DateOnly RangeStart,
    DateOnly RangeEnd,
    string TimeZoneId,
    int PostsPerWeek,
    int Seed);

/// <summary>
/// Corpo da requisição para gerar um pacote de ideias.
/// </summary>
/// <param name="WorkspaceId">Workspace proprietário.</param>
/// <param name="RangeStart">Data inicial inclusiva.</param>
/// <param name="RangeEnd">Data final inclusiva.</param>
/// <param name="TimeZoneId">Fuso IANA do workspace.</param>
/// <param name="PostsPerWeek">Teto de ideias por semana (1–7).</param>
public sealed record GenerateIdeaPackRequest(
    Guid WorkspaceId,
    DateOnly RangeStart,
    DateOnly RangeEnd,
    string TimeZoneId,
    int PostsPerWeek);

/// <summary>
/// Corpo da revisão de uma ideia do pacote.
/// </summary>
/// <param name="Hook">Novo gancho.</param>
/// <param name="Angle">Novo ângulo.</param>
/// <param name="Cta">Novo CTA.</param>
/// <param name="VisualDirection">Nova direção visual.</param>
/// <param name="Scenes">Novo roteiro.</param>
/// <param name="Slides">Novos slides.</param>
public sealed record ReviseContentIdeaRequest(
    string Hook,
    string Angle,
    string Cta,
    string? VisualDirection,
    IReadOnlyList<ContentIdeaScene>? Scenes,
    IReadOnlyList<ContentIdeaSlide>? Slides);

/// <summary>
/// Comentário da decisão autenticada sobre o pacote.
/// </summary>
/// <param name="Comment">Obrigatório em recusa e pedido de ajuste.</param>
public sealed record IdeaPackDecisionRequest(string? Comment);

/// <summary>
/// Corpo da requisição para emissão de link de aprovação orgânica compartilhável.
/// </summary>
/// <param name="WorkspaceId">Workspace cujos posts pendentes entram no pacote.</param>
/// <param name="ExpiresAtUtc">Expiração obrigatória do link em UTC.</param>
public sealed record CreateApprovalLinkApiRequest(Guid WorkspaceId, DateTime ExpiresAtUtc);
