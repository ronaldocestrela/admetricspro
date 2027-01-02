using System.Text;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Application.Planning.Videos;

/// <summary>
/// Brief determinístico para geração de vídeo orgânico.
/// </summary>
/// <param name="CaptionBody">Corpo da legenda sem linha de hashtags.</param>
/// <param name="Pillar">Pilar editorial.</param>
/// <param name="Platform">Rede de destino.</param>
/// <param name="Format">Formato de vídeo do post.</param>
/// <param name="Persona">Persona do Brand Voice.</param>
/// <param name="Tone">Tom de voz.</param>
/// <param name="BusinessSummary">Resumo do negócio, se informado.</param>
/// <param name="TargetAudience">Público-alvo, se informado.</param>
/// <param name="MainOffer">Oferta principal, se informada.</param>
/// <param name="Differentiators">Diferenciais, se informados.</param>
/// <param name="PrimaryColor">Cor primária da identidade visual.</param>
/// <param name="SecondaryColor">Cor secundária da identidade visual.</param>
/// <param name="AccentColor">Cor de destaque da identidade visual.</param>
/// <param name="AspectRatio">Proporção solicitada ao modelo (9:16).</param>
/// <param name="DurationSeconds">Duração alvo em segundos.</param>
/// <param name="Hook">Gancho da ideia, quando houver.</param>
/// <param name="Cta">Chamada para ação da ideia, quando houver.</param>
/// <param name="Scenes">Cenas do roteiro aprovado.</param>
/// <param name="LogoReferenceContent">Bytes da logo do cliente, quando configurada.</param>
/// <param name="LogoReferenceMimeType">MIME da logo de referência.</param>
public sealed record VideoBrief(
    string CaptionBody,
    ContentPillar Pillar,
    OrganicPlatform Platform,
    OrganicPostFormat Format,
    string Persona,
    string Tone,
    string? BusinessSummary,
    string? TargetAudience,
    string? MainOffer,
    string? Differentiators,
    string? PrimaryColor,
    string? SecondaryColor,
    string? AccentColor,
    string AspectRatio,
    int DurationSeconds,
    string? Hook,
    string? Cta,
    IReadOnlyList<string> Scenes,
    byte[]? LogoReferenceContent,
    string? LogoReferenceMimeType)
{
    /// <summary>
    /// Indica se há logo de referência anexada ao brief.
    /// </summary>
    public bool HasLogoReference =>
        LogoReferenceContent is { Length: > 0 }
        && !string.IsNullOrWhiteSpace(LogoReferenceMimeType);

    /// <summary>
    /// Serializa o brief em texto para o prompt do modelo de vídeo.
    /// </summary>
    /// <returns>Texto do prompt.</returns>
    public string ToPromptText()
    {
        var sb = new StringBuilder();
        sb.AppendLine(Format switch
        {
            OrganicPostFormat.StoryVideo => "Crie um vídeo vertical curto para Story em rede social.",
            OrganicPostFormat.TikTokVideo => "Crie um vídeo vertical curto para TikTok.",
            _ => "Crie um vídeo vertical curto para Reel em rede social.",
        });
        sb.AppendLine($"Duração alvo: {DurationSeconds} segundos.");
        sb.AppendLine($"Proporção: {AspectRatio}.");
        sb.AppendLine($"Persona da marca: {Persona}");
        sb.AppendLine($"Tom: {Tone}");
        if (!string.IsNullOrWhiteSpace(BusinessSummary))
        {
            sb.AppendLine($"Negócio: {BusinessSummary}");
        }

        if (!string.IsNullOrWhiteSpace(TargetAudience))
        {
            sb.AppendLine($"Público-alvo: {TargetAudience}");
        }

        if (!string.IsNullOrWhiteSpace(MainOffer))
        {
            sb.AppendLine($"Oferta principal: {MainOffer}");
        }

        if (!string.IsNullOrWhiteSpace(Differentiators))
        {
            sb.AppendLine($"Diferenciais: {Differentiators}");
        }

        AppendColorLine(sb);
        sb.AppendLine($"Pilar editorial: {Pillar}");
        sb.AppendLine($"Rede: {Platform}");
        if (!string.IsNullOrWhiteSpace(Hook))
        {
            sb.AppendLine($"Gancho: {Hook}");
        }

        if (Scenes.Count > 0)
        {
            sb.AppendLine("Roteiro aprovado:");
            for (var index = 0; index < Scenes.Count; index++)
            {
                sb.AppendLine($"Cena {index + 1}: {Scenes[index]}");
            }
        }

        if (!string.IsNullOrWhiteSpace(Cta))
        {
            sb.AppendLine($"CTA: {Cta}");
        }

        sb.AppendLine($"Ideia da legenda aprovada: {CaptionBody}");
        if (HasLogoReference)
        {
            sb.AppendLine(
                "Use a imagem de referência anexada como logotipo oficial do cliente. "
                + "Incorpore-a de forma legível, sem distorcer nem redesenhar a marca.");
        }
        else
        {
            sb.AppendLine("Não invente logotipo, oferta, preço ou dados ausentes acima.");
        }

        sb.AppendLine("Não retrate pessoa real identificável.");
        sb.AppendLine("Não use trilha musical de marca licenciada. Áudio ambiente original é permitido.");
        sb.AppendLine("Não inclua hashtags. Não grave texto de legenda queimada no vídeo.");
        return sb.ToString();
    }

    private void AppendColorLine(StringBuilder sb)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(PrimaryColor))
        {
            parts.Add($"primária {PrimaryColor}");
        }

        if (!string.IsNullOrWhiteSpace(SecondaryColor))
        {
            parts.Add($"secundária {SecondaryColor}");
        }

        if (!string.IsNullOrWhiteSpace(AccentColor))
        {
            parts.Add($"destaque {AccentColor}");
        }

        if (parts.Count > 0)
        {
            sb.AppendLine($"Cores da identidade visual: {string.Join("; ", parts)}");
        }
    }
}
