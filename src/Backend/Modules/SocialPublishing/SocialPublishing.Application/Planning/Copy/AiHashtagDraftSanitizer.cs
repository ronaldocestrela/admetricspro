using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;

namespace SocialPublishing.Application.Planning.Copy;

/// <summary>
/// Torna hashtags geradas por IA compatíveis com <see cref="HashtagGroup"/> antes do gate de aceitação.
/// </summary>
public static class AiHashtagDraftSanitizer
{
    /// <summary>
    /// Remove duplicatas entre grupos, tokens inválidos e aplica o teto efetivo da rede.
    /// </summary>
    /// <param name="platform">Rede de destino.</param>
    /// <param name="profileHashtagLimit">Teto configurado no perfil de marca.</param>
    /// <param name="draft">Rascunho bruto do provedor.</param>
    /// <returns>Rascunho com hashtags saneadas; a legenda permanece inalterada.</returns>
    public static GeneratedCopyDraft Sanitize(
        OrganicPlatform platform,
        int profileHashtagLimit,
        GeneratedCopyDraft draft)
    {
        var effectiveLimit = Math.Min(profileHashtagLimit, HashtagGroup.GetNetworkHashtagLimit(platform));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var brand = new List<string>();
        var niche = new List<string>();
        var reach = new List<string>();
        var total = 0;

        Collect(draft.BrandHashtags, brand);
        Collect(draft.NicheHashtags, niche);
        Collect(draft.ReachHashtags, reach);

        return new GeneratedCopyDraft(draft.Caption, brand, niche, reach);

        void Collect(IEnumerable<string> source, List<string> target)
        {
            foreach (var raw in source)
            {
                if (total >= effectiveLimit)
                {
                    return;
                }

                var normalized = NormalizeToken(raw);
                if (normalized is null)
                {
                    continue;
                }

                if (!seen.Add(normalized))
                {
                    continue;
                }

                target.Add(normalized);
                total++;
            }
        }
    }

    private static string? NormalizeToken(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var tag = raw.Trim();
        if (tag.StartsWith('#'))
        {
            tag = tag[1..].Trim();
        }

        if (string.IsNullOrWhiteSpace(tag) || tag.Contains(' ', StringComparison.Ordinal))
        {
            return null;
        }

        return tag;
    }
}