using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Posts;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Application.Planning.Images;

/// <summary>
/// Monta brief de imagem a partir do Brand Voice, do post aprovado e, quando houver, da ideia.
/// </summary>
public static class ImageBriefBuilder
{
    /// <summary>
    /// Proporção padrão de feed no Instagram.
    /// </summary>
    public const string InstagramFeedAspectRatio = "4:5";

    /// <summary>
    /// Proporção padrão de feed na Facebook Page.
    /// </summary>
    public const string FacebookFeedAspectRatio = "1:1";

    /// <summary>
    /// Proporção de Story estático.
    /// </summary>
    public const string StoryAspectRatio = "9:16";

    /// <summary>
    /// Constrói o brief para geração de imagem de feed.
    /// </summary>
    /// <param name="brandVoice">Perfil de voz de marca do workspace.</param>
    /// <param name="post">Post orgânico aprovado.</param>
    /// <param name="imageSize">Resolução alvo (ex.: 1K).</param>
    /// <param name="optionalDirection">Direcionamento visual opcional.</param>
    /// <param name="logoReferenceContent">Bytes da logo do cliente, quando disponíveis.</param>
    /// <param name="logoReferenceMimeType">MIME da logo de referência.</param>
    /// <returns>Brief pronto para o adaptador de imagem.</returns>
    public static ImageBrief Build(
        BrandVoiceProfile brandVoice,
        OrganicPost post,
        string imageSize,
        string? optionalDirection,
        byte[]? logoReferenceContent = null,
        string? logoReferenceMimeType = null)
    {
        ArgumentNullException.ThrowIfNull(brandVoice);
        ArgumentNullException.ThrowIfNull(post);

        return CreateBrief(
            brandVoice,
            post,
            imageSize,
            optionalDirection,
            logoReferenceContent,
            logoReferenceMimeType,
            ResolveAspectRatio(post),
            slideTitle: null,
            slideIndex: null,
            slideCount: null);
    }

    /// <summary>
    /// Constrói um ou mais briefs conforme o formato do post.
    /// </summary>
    /// <param name="brandVoice">Perfil de voz de marca.</param>
    /// <param name="post">Post aprovado.</param>
    /// <param name="imageSize">Resolução alvo.</param>
    /// <param name="idea">Ideia de origem, quando o post foi materializado.</param>
    /// <param name="optionalDirection">Direção HTTP, usada só no feed legado sem ideia.</param>
    /// <param name="logoReferenceContent">Bytes da logo, se houver.</param>
    /// <param name="logoReferenceMimeType">MIME da logo.</param>
    /// <returns>Lista de briefs ou falha de formato.</returns>
    public static Result<IReadOnlyList<ImageBrief>> BuildMany(
        BrandVoiceProfile brandVoice,
        OrganicPost post,
        string imageSize,
        ContentIdea? idea,
        string? optionalDirection,
        byte[]? logoReferenceContent = null,
        string? logoReferenceMimeType = null)
    {
        ArgumentNullException.ThrowIfNull(brandVoice);
        ArgumentNullException.ThrowIfNull(post);

        if (post.Format is OrganicPostFormat.Reel or OrganicPostFormat.TikTokVideo or OrganicPostFormat.StoryVideo)
        {
            return Result<IReadOnlyList<ImageBrief>>.Failure(SocialErrors.ImageGenerationFormatUnsupported);
        }

        if (post.Format == OrganicPostFormat.FeedCarousel)
        {
            return BuildCarousel(brandVoice, post, imageSize, idea, logoReferenceContent, logoReferenceMimeType);
        }

        if (post.Format is not (OrganicPostFormat.FeedImage or OrganicPostFormat.StoryImage))
        {
            return Result<IReadOnlyList<ImageBrief>>.Failure(SocialErrors.ImageGenerationFormatUnsupported);
        }

        var direction = idea is not null
            ? idea.VisualDirection
            : optionalDirection;
        var brief = CreateBrief(
            brandVoice,
            post,
            imageSize,
            direction,
            logoReferenceContent,
            logoReferenceMimeType,
            ResolveAspectRatio(post),
            slideTitle: null,
            slideIndex: null,
            slideCount: null);
        return Result<IReadOnlyList<ImageBrief>>.Success([brief]);
    }

    private static Result<IReadOnlyList<ImageBrief>> BuildCarousel(
        BrandVoiceProfile brandVoice,
        OrganicPost post,
        string imageSize,
        ContentIdea? idea,
        byte[]? logoReferenceContent,
        string? logoReferenceMimeType)
    {
        if (idea is null || idea.Slides.Count < 2 || idea.Slides.Count > 10)
        {
            return Result<IReadOnlyList<ImageBrief>>.Failure(SocialErrors.CarouselSlideCountInvalid);
        }

        var briefs = new List<ImageBrief>(idea.Slides.Count);
        for (var index = 0; index < idea.Slides.Count; index++)
        {
            var slide = idea.Slides[index];
            briefs.Add(CreateBrief(
                brandVoice,
                post,
                imageSize,
                slide.VisualDirection,
                logoReferenceContent,
                logoReferenceMimeType,
                ResolveAspectRatio(post),
                slide.Title,
                index,
                idea.Slides.Count));
        }

        return Result<IReadOnlyList<ImageBrief>>.Success(briefs);
    }

    private static ImageBrief CreateBrief(
        BrandVoiceProfile brandVoice,
        OrganicPost post,
        string imageSize,
        string? optionalDirection,
        byte[]? logoReferenceContent,
        string? logoReferenceMimeType,
        string aspectRatio,
        string? slideTitle,
        int? slideIndex,
        int? slideCount)
    {
        var captionBody = OrganicCaptionBodyExtractor.GetBodyWithoutHashtags(post.Caption);
        return new ImageBrief(
            captionBody,
            post.Pillar,
            post.Platform,
            brandVoice.Persona,
            brandVoice.Tone,
            brandVoice.BusinessProfile?.BusinessSummary,
            brandVoice.BusinessProfile?.TargetAudience,
            brandVoice.BusinessProfile?.MainOffer,
            brandVoice.BusinessProfile?.Differentiators,
            brandVoice.VisualIdentity?.PrimaryColor,
            brandVoice.VisualIdentity?.SecondaryColor,
            brandVoice.VisualIdentity?.AccentColor,
            aspectRatio,
            imageSize,
            optionalDirection,
            logoReferenceContent,
            logoReferenceMimeType,
            post.Format,
            slideTitle,
            slideIndex,
            slideCount);
    }

    private static string ResolveAspectRatio(OrganicPost post)
    {
        if (post.Format == OrganicPostFormat.StoryImage)
        {
            return StoryAspectRatio;
        }

        return post.Platform switch
        {
            OrganicPlatform.Instagram => InstagramFeedAspectRatio,
            OrganicPlatform.FacebookPage => FacebookFeedAspectRatio,
            _ => FacebookFeedAspectRatio,
        };
    }
}
