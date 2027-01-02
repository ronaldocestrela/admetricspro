using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Posts;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Application.Planning.Videos;

/// <summary>
/// Monta brief de vídeo a partir do Brand Voice, do post aprovado e, quando houver, da ideia.
/// </summary>
public static class VideoBriefBuilder
{
    /// <summary>
    /// Proporção vertical exigida por Reel, TikTok e Story em vídeo.
    /// </summary>
    public const string VerticalAspectRatio = "9:16";

    /// <summary>
    /// Constrói o brief de geração de vídeo.
    /// </summary>
    /// <param name="brandVoice">Perfil de voz de marca do workspace.</param>
    /// <param name="post">Post orgânico aprovado.</param>
    /// <param name="idea">Ideia de origem, quando o post foi materializado.</param>
    /// <param name="logoReferenceContent">Bytes da logo do cliente, quando disponíveis.</param>
    /// <param name="logoReferenceMimeType">MIME da logo de referência.</param>
    /// <returns>Brief pronto para o adaptador de vídeo ou falha de formato.</returns>
    public static Result<VideoBrief> Build(
        BrandVoiceProfile brandVoice,
        OrganicPost post,
        ContentIdea? idea,
        byte[]? logoReferenceContent = null,
        string? logoReferenceMimeType = null)
    {
        ArgumentNullException.ThrowIfNull(brandVoice);
        ArgumentNullException.ThrowIfNull(post);

        if (post.Format is not (OrganicPostFormat.Reel or OrganicPostFormat.TikTokVideo or OrganicPostFormat.StoryVideo))
        {
            return Result<VideoBrief>.Failure(SocialErrors.VideoGenerationFormatUnsupported);
        }

        var scenes = idea?.Scenes.Select(scene => scene.Text).ToArray() ?? [];
        var brief = new VideoBrief(
            OrganicCaptionBodyExtractor.GetBodyWithoutHashtags(post.Caption),
            post.Pillar,
            post.Platform,
            post.Format,
            brandVoice.Persona,
            brandVoice.Tone,
            brandVoice.BusinessProfile?.BusinessSummary,
            brandVoice.BusinessProfile?.TargetAudience,
            brandVoice.BusinessProfile?.MainOffer,
            brandVoice.BusinessProfile?.Differentiators,
            brandVoice.VisualIdentity?.PrimaryColor,
            brandVoice.VisualIdentity?.SecondaryColor,
            brandVoice.VisualIdentity?.AccentColor,
            VerticalAspectRatio,
            VideoDurationLimits.DefaultSeconds,
            idea?.Hook,
            idea?.Cta,
            scenes,
            logoReferenceContent,
            logoReferenceMimeType);

        return Result<VideoBrief>.Success(brief);
    }
}
