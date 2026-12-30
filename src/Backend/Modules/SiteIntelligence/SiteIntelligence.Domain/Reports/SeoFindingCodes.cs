namespace SiteIntelligence.Domain.Reports;

/// <summary>
/// Códigos estáveis dos achados determinísticos de SEO.
/// </summary>
public static class SeoFindingCodes
{
    /// <summary>Página de oferta com diretiva noindex.</summary>
    public const string OfferNoIndex = "Seo.OfferNoIndex";

    /// <summary>Página HTML 2xx sem link canonical.</summary>
    public const string CanonicalMissing = "Seo.CanonicalMissing";

    /// <summary>Canonical aponta para outro host.</summary>
    public const string CanonicalOffHost = "Seo.CanonicalOffHost";

    /// <summary>robots.txt bloqueia a raiz do site.</summary>
    public const string RobotsBlocksRoot = "Seo.RobotsBlocksRoot";

    /// <summary>Title ausente.</summary>
    public const string TitleMissing = "Seo.TitleMissing";

    /// <summary>Title repetido entre páginas da amostra.</summary>
    public const string TitleDuplicate = "Seo.TitleDuplicate";

    /// <summary>Title acima de 60 caracteres.</summary>
    public const string TitleTooLong = "Seo.TitleTooLong";

    /// <summary>Meta description ausente.</summary>
    public const string MetaDescriptionMissing = "Seo.MetaDescriptionMissing";

    /// <summary>Meta description repetida entre páginas da amostra.</summary>
    public const string MetaDescriptionDuplicate = "Seo.MetaDescriptionDuplicate";

    /// <summary>Meta description acima de 160 caracteres.</summary>
    public const string MetaDescriptionTooLong = "Seo.MetaDescriptionTooLong";

    /// <summary>Página sem h1.</summary>
    public const string H1Missing = "Seo.H1Missing";

    /// <summary>Página com mais de um h1.</summary>
    public const string H1Multiple = "Seo.H1Multiple";

    /// <summary>Imagem sem atributo alt.</summary>
    public const string ImageAltMissing = "Seo.ImageAltMissing";

    /// <summary>Link interno cujo status coletado é 4xx ou 5xx.</summary>
    public const string InternalLinkBroken = "Seo.InternalLinkBroken";

    /// <summary>Página de oferta com texto visível abaixo do mínimo.</summary>
    public const string OfferTextTooShort = "Seo.OfferTextTooShort";

    /// <summary>Home sem JSON-LD.</summary>
    public const string JsonLdMissingOnHome = "Seo.JsonLdMissingOnHome";

    /// <summary>Nome em Organization ou LocalBusiness diverge do workspace.</summary>
    public const string OrganizationNameMismatch = "Seo.OrganizationNameMismatch";

    /// <summary>FAQ visível sem schema FAQPage.</summary>
    public const string FaqWithoutSchema = "Seo.FaqWithoutSchema";

    /// <summary>sitemap.xml ausente no snapshot.</summary>
    public const string SitemapMissing = "Seo.SitemapMissing";

    /// <summary>sitemap.xml lista URL de outro host.</summary>
    public const string SitemapOffHost = "Seo.SitemapOffHost";

    /// <summary>URL do sitemap na amostra devolveu 4xx ou 5xx.</summary>
    public const string SitemapUrlHttpError = "Seo.SitemapUrlHttpError";

    /// <summary>LCP acima de 4 segundos.</summary>
    public const string LcpPoor = "Seo.LcpPoor";

    /// <summary>INP acima de 500 milissegundos.</summary>
    public const string InpPoor = "Seo.InpPoor";

    /// <summary>CLS acima de 0,25.</summary>
    public const string ClsPoor = "Seo.ClsPoor";
}
