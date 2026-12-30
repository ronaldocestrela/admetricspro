using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Domain.Ideation;

/// <summary>
/// Ideia de conteúdo orgânico pertencente a um <see cref="ContentIdeaPack"/>. Não possui status próprio.
/// </summary>
public sealed class ContentIdea : Entity<Guid>
{
    private readonly List<ContentIdeaScene> _scenes = [];
    private readonly List<ContentIdeaSlide> _slides = [];

    private ContentIdea(
        Guid id,
        DateOnly localDate,
        OrganicPlatform platform,
        OrganicPostFormat format,
        ContentPillar pillar,
        string hook,
        string angle,
        string cta,
        Guid strategyProposalId,
        string strategyCitation,
        string? visualDirection,
        bool dropped)
        : base(id)
    {
        LocalDate = localDate;
        Platform = platform;
        Format = format;
        Pillar = pillar;
        Hook = hook;
        Angle = angle;
        Cta = cta;
        StrategyProposalId = strategyProposalId;
        StrategyCitation = strategyCitation;
        VisualDirection = visualDirection;
        Dropped = dropped;
    }

    private ContentIdea()
        : base(Guid.Empty)
    {
        Hook = string.Empty;
        Angle = string.Empty;
        Cta = string.Empty;
        StrategyCitation = string.Empty;
    }

    /// <summary>
    /// Obtém o identificador do pacote dono, quando já persistido.
    /// </summary>
    public Guid PackId { get; private set; }

    /// <summary>
    /// Obtém a data civil da ideia no fuso do workspace.
    /// </summary>
    public DateOnly LocalDate { get; private set; }

    /// <summary>
    /// Obtém a rede de destino.
    /// </summary>
    public OrganicPlatform Platform { get; private set; }

    /// <summary>
    /// Obtém o formato proposto.
    /// </summary>
    public OrganicPostFormat Format { get; private set; }

    /// <summary>
    /// Obtém o pilar editorial.
    /// </summary>
    public ContentPillar Pillar { get; private set; }

    /// <summary>
    /// Obtém o gancho.
    /// </summary>
    public string Hook { get; private set; }

    /// <summary>
    /// Obtém o ângulo.
    /// </summary>
    public string Angle { get; private set; }

    /// <summary>
    /// Obtém a chamada para ação.
    /// </summary>
    public string Cta { get; private set; }

    /// <summary>
    /// Obtém o identificador da estratégia vigente citada.
    /// </summary>
    public Guid StrategyProposalId { get; private set; }

    /// <summary>
    /// Obtém a chave do item de plano ou da mensagem de funil executada.
    /// </summary>
    public string StrategyCitation { get; private set; }

    /// <summary>
    /// Obtém a direção visual de feed ou Story estático, quando houver.
    /// </summary>
    public string? VisualDirection { get; private set; }

    /// <summary>
    /// Indica se a agência dropou a ideia antes do envio ao cliente.
    /// </summary>
    public bool Dropped { get; private set; }

    /// <summary>
    /// Obtém as cenas do roteiro de vídeo.
    /// </summary>
    public IReadOnlyList<ContentIdeaScene> Scenes => _scenes.AsReadOnly();

    /// <summary>
    /// Obtém os slides do carrossel.
    /// </summary>
    public IReadOnlyList<ContentIdeaSlide> Slides => _slides.AsReadOnly();

    /// <summary>
    /// Cria uma ideia válida segundo formato, rede, roteiro e termos proibidos.
    /// </summary>
    /// <param name="localDate">Data civil no fuso do workspace.</param>
    /// <param name="platform">Rede de destino.</param>
    /// <param name="format">Formato proposto.</param>
    /// <param name="pillar">Pilar editorial.</param>
    /// <param name="hook">Gancho.</param>
    /// <param name="angle">Ângulo.</param>
    /// <param name="cta">Chamada para ação.</param>
    /// <param name="strategyProposalId">Estratégia vigente citada.</param>
    /// <param name="strategyCitation">Chave do item de plano ou da mensagem de funil.</param>
    /// <param name="visualDirection">Direção visual, obrigatória em feed e Story estático.</param>
    /// <param name="scenes">Cenas do roteiro, obrigatórias em vídeo.</param>
    /// <param name="slides">Slides, obrigatórios em carrossel.</param>
    /// <param name="forbiddenTerms">Termos proibidos do Brand Voice e do dossiê.</param>
    /// <returns>Ideia válida ou erro de formato/pacote.</returns>
    public static Result<ContentIdea> Create(
        DateOnly localDate,
        OrganicPlatform platform,
        OrganicPostFormat format,
        ContentPillar pillar,
        string hook,
        string angle,
        string cta,
        Guid strategyProposalId,
        string strategyCitation,
        string? visualDirection,
        IReadOnlyList<ContentIdeaScene>? scenes,
        IReadOnlyList<ContentIdeaSlide>? slides,
        IReadOnlyCollection<string> forbiddenTerms)
    {
        var formatSupport = OrganicFormatSupport.Validate(platform, format);
        if (formatSupport.IsFailure)
        {
            return Result<ContentIdea>.Failure(formatSupport.Error);
        }

        if (strategyProposalId == Guid.Empty
            || !Enum.IsDefined(pillar)
            || !TryNormalizeRequired(hook, ContentIdeaLimits.MaxShortTextLength, out var normalizedHook)
            || !TryNormalizeRequired(angle, ContentIdeaLimits.MaxShortTextLength, out var normalizedAngle)
            || !TryNormalizeRequired(cta, ContentIdeaLimits.MaxShortTextLength, out var normalizedCta)
            || !TryNormalizeRequired(strategyCitation, ContentIdeaLimits.MaxShortTextLength, out var normalizedCitation))
        {
            return Result<ContentIdea>.Failure(SocialErrors.IdeaPackInvalid);
        }

        string? normalizedDirection = null;
        var normalizedScenes = new List<ContentIdeaScene>();
        var normalizedSlides = new List<ContentIdeaSlide>();

        if (format is OrganicPostFormat.FeedImage or OrganicPostFormat.StoryImage)
        {
            if (!TryNormalizeRequired(visualDirection, ContentIdeaLimits.MaxDirectionLength, out normalizedDirection))
            {
                return Result<ContentIdea>.Failure(SocialErrors.IdeaPackInvalid);
            }
        }
        else if (format is OrganicPostFormat.Reel or OrganicPostFormat.TikTokVideo or OrganicPostFormat.StoryVideo)
        {
            if (!TryNormalizeScenes(scenes, normalizedScenes))
            {
                return Result<ContentIdea>.Failure(SocialErrors.IdeaPackInvalid);
            }
        }
        else if (format == OrganicPostFormat.FeedCarousel)
        {
            if (!TryNormalizeSlides(slides, normalizedSlides))
            {
                return Result<ContentIdea>.Failure(SocialErrors.IdeaPackInvalid);
            }
        }
        else
        {
            return Result<ContentIdea>.Failure(SocialErrors.IdeaPackInvalid);
        }

        var idea = new ContentIdea(
            Guid.NewGuid(),
            localDate,
            platform,
            format,
            pillar,
            normalizedHook,
            normalizedAngle,
            normalizedCta,
            strategyProposalId,
            normalizedCitation,
            normalizedDirection,
            dropped: false);
        idea._scenes.AddRange(normalizedScenes);
        idea._slides.AddRange(normalizedSlides);

        if (idea.ContainsForbiddenTerm(forbiddenTerms))
        {
            return Result<ContentIdea>.Failure(SocialErrors.IdeaPackInvalid);
        }

        return Result<ContentIdea>.Success(idea);
    }

    /// <summary>
    /// Associa a ideia ao pacote persistido.
    /// </summary>
    /// <param name="packId">Identificador do pacote.</param>
    internal void AttachToPack(Guid packId) => PackId = packId;

    /// <summary>
    /// Verifica se algum texto da ideia contém termo proibido.
    /// </summary>
    /// <param name="forbiddenTerms">Termos proibidos.</param>
    /// <returns><c>true</c> quando houver ocorrência.</returns>
    public bool ContainsForbiddenTerm(IReadOnlyCollection<string> forbiddenTerms)
    {
        if (forbiddenTerms.Count == 0)
        {
            return false;
        }

        var texts = new List<string> { Hook, Angle, Cta, StrategyCitation };
        if (!string.IsNullOrWhiteSpace(VisualDirection))
        {
            texts.Add(VisualDirection);
        }

        texts.AddRange(_scenes.Select(scene => scene.Text));
        texts.AddRange(_slides.Select(slide => slide.Title));
        texts.AddRange(_slides.Select(slide => slide.VisualDirection));

        foreach (var term in forbiddenTerms)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                continue;
            }

            if (texts.Any(text => text.Contains(term.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryNormalizeRequired(string? value, int maxLength, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        normalized = value.Trim();
        return normalized.Length <= maxLength;
    }

    private static bool TryNormalizeScenes(IReadOnlyList<ContentIdeaScene>? scenes, List<ContentIdeaScene> destination)
    {
        if (scenes is null || scenes.Count == 0 || scenes.Count > ContentIdeaLimits.MaxScenes)
        {
            return false;
        }

        foreach (var scene in scenes)
        {
            if (!TryNormalizeRequired(scene.Text, ContentIdeaLimits.MaxDirectionLength, out var text))
            {
                return false;
            }

            destination.Add(new ContentIdeaScene(text));
        }

        return true;
    }

    private static bool TryNormalizeSlides(IReadOnlyList<ContentIdeaSlide>? slides, List<ContentIdeaSlide> destination)
    {
        if (slides is null
            || slides.Count < ContentIdeaLimits.MinCarouselSlides
            || slides.Count > ContentIdeaLimits.MaxCarouselSlides)
        {
            return false;
        }

        foreach (var slide in slides)
        {
            if (!TryNormalizeRequired(slide.Title, ContentIdeaLimits.MaxShortTextLength, out var title)
                || !TryNormalizeRequired(slide.VisualDirection, ContentIdeaLimits.MaxDirectionLength, out var direction))
            {
                return false;
            }

            destination.Add(new ContentIdeaSlide(title, direction));
        }

        return true;
    }
}
