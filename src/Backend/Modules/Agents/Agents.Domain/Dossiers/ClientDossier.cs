using Agents.Domain;
using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain.Dossiers;

/// <summary>
/// Briefing versionado do cliente. Cada revisão é uma instância; a vigente é a de maior número não substituída.
/// </summary>
public sealed class ClientDossier : AggregateRoot<Guid>
{
    private readonly List<AcquisitionChannel> _channels;
    private readonly List<string> _destinationHostAllowlist;

    private ClientDossier(
        Guid id,
        Guid workspaceId,
        string siteUrl,
        string offer,
        string icp,
        decimal monthlyMediaBudget,
        IReadOnlyList<AcquisitionChannel> channels,
        DossierMarket market,
        DossierRestrictions restrictions,
        IReadOnlyList<string> destinationHostAllowlist,
        int version,
        DossierStatus status)
        : base(id)
    {
        WorkspaceId = workspaceId;
        SiteUrl = siteUrl;
        Offer = offer;
        Icp = icp;
        MonthlyMediaBudget = monthlyMediaBudget;
        _channels = [.. channels];
        Market = market;
        Restrictions = restrictions;
        _destinationHostAllowlist = [.. destinationHostAllowlist];
        Version = version;
        Status = status;
    }

    private ClientDossier()
        : base(Guid.Empty)
    {
        SiteUrl = string.Empty;
        Offer = string.Empty;
        Icp = string.Empty;
        _channels = [];
        _destinationHostAllowlist = [];
        Market = null!;
        Restrictions = null!;
    }

    /// <summary>
    /// Obtém o identificador do workspace.
    /// </summary>
    public Guid WorkspaceId { get; private set; }

    /// <summary>
    /// Obtém a URL absoluta https do site, aparada, sem reescrever o caminho.
    /// </summary>
    public string SiteUrl { get; private set; }

    /// <summary>
    /// Obtém a oferta, já aparada.
    /// </summary>
    public string Offer { get; private set; }

    /// <summary>
    /// Obtém o ICP, já aparado.
    /// </summary>
    public string Icp { get; private set; }

    /// <summary>
    /// Obtém o orçamento mensal de mídia. Zero é válido.
    /// </summary>
    public decimal MonthlyMediaBudget { get; private set; }

    /// <summary>
    /// Obtém os canais autorizados, na ordem informada, sem duplicata.
    /// </summary>
    public IReadOnlyList<AcquisitionChannel> Channels => _channels;

    /// <summary>
    /// Obtém a praça.
    /// </summary>
    public DossierMarket Market { get; private set; }

    /// <summary>
    /// Obtém as restrições extras do briefing.
    /// </summary>
    public DossierRestrictions Restrictions { get; private set; }

    /// <summary>
    /// Obtém a allowlist curta de hosts de URL de destino, além do host do site.
    /// </summary>
    public IReadOnlyList<string> DestinationHostAllowlist => _destinationHostAllowlist;

    /// <summary>
    /// Obtém o número da versão. A primeira é 1.
    /// </summary>
    public int Version { get; private set; }

    /// <summary>
    /// Obtém a situação desta revisão.
    /// </summary>
    public DossierStatus Status { get; private set; }

    /// <summary>
    /// Cria a versão 1 vigente.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="siteUrl">URL absoluta https do site.</param>
    /// <param name="offer">Oferta do cliente.</param>
    /// <param name="icp">ICP do cliente.</param>
    /// <param name="monthlyMediaBudget">Orçamento mensal de mídia. Zero é válido.</param>
    /// <param name="channels">Canais autorizados. Lista vazia é válida; nulo não.</param>
    /// <param name="country">País da praça.</param>
    /// <param name="city">Cidade da praça, ou nulo.</param>
    /// <param name="forbiddenTerms">Termos proibidos extras. Nulo vira lista vazia.</param>
    /// <param name="competitors">Concorrentes. Nulo vira lista vazia.</param>
    /// <param name="disallowedClaims">Promessas que não podem ser feitas. Nulo vira lista vazia.</param>
    /// <param name="destinationHostAllowlist">Hosts extras de URL de destino. Nulo vira lista vazia.</param>
    /// <returns>
    /// A revisão criada, <see cref="AgentsErrors.WorkspaceRequired"/> ou <see cref="AgentsErrors.DossierInvalid"/>.
    /// </returns>
    public static Result<ClientDossier> Create(
        Guid workspaceId,
        string siteUrl,
        string offer,
        string icp,
        decimal monthlyMediaBudget,
        IReadOnlyList<AcquisitionChannel>? channels,
        string? country,
        string? city,
        IReadOnlyList<string>? forbiddenTerms,
        IReadOnlyList<string>? competitors,
        IReadOnlyList<string>? disallowedClaims,
        IReadOnlyList<string>? destinationHostAllowlist = null)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<ClientDossier>.Failure(AgentsErrors.WorkspaceRequired);
        }

        var content = Compose(
            siteUrl,
            offer,
            icp,
            monthlyMediaBudget,
            channels,
            country,
            city,
            forbiddenTerms,
            competitors,
            disallowedClaims,
            destinationHostAllowlist);
        if (content.IsFailure)
        {
            return Result<ClientDossier>.Failure(content.Error);
        }

        return Result<ClientDossier>.Success(From(Guid.NewGuid(), workspaceId, content.Value, version: 1, DossierStatus.Current));
    }

    /// <summary>
    /// Marca esta revisão como <see cref="DossierStatus.Superseded"/> e devolve a próxima versão vigente.
    /// O conteúdo inválido não altera esta revisão. Uma revisão já substituída não gera sucessora.
    /// </summary>
    /// <param name="siteUrl">URL absoluta https do site.</param>
    /// <param name="offer">Oferta do cliente.</param>
    /// <param name="icp">ICP do cliente.</param>
    /// <param name="monthlyMediaBudget">Orçamento mensal de mídia. Zero é válido.</param>
    /// <param name="channels">Canais autorizados. Lista vazia é válida; nulo não.</param>
    /// <param name="country">País da praça.</param>
    /// <param name="city">Cidade da praça, ou nulo.</param>
    /// <param name="forbiddenTerms">Termos proibidos extras. Nulo vira lista vazia.</param>
    /// <param name="competitors">Concorrentes. Nulo vira lista vazia.</param>
    /// <param name="disallowedClaims">Promessas que não podem ser feitas. Nulo vira lista vazia.</param>
    /// <param name="destinationHostAllowlist">Hosts extras de URL de destino. Nulo vira lista vazia.</param>
    /// <returns>A sucessora ou <see cref="AgentsErrors.DossierInvalid"/>.</returns>
    public Result<ClientDossier> Replace(
        string siteUrl,
        string offer,
        string icp,
        decimal monthlyMediaBudget,
        IReadOnlyList<AcquisitionChannel>? channels,
        string? country,
        string? city,
        IReadOnlyList<string>? forbiddenTerms,
        IReadOnlyList<string>? competitors,
        IReadOnlyList<string>? disallowedClaims,
        IReadOnlyList<string>? destinationHostAllowlist = null)
    {
        var content = Compose(
            siteUrl,
            offer,
            icp,
            monthlyMediaBudget,
            channels,
            country,
            city,
            forbiddenTerms,
            competitors,
            disallowedClaims,
            destinationHostAllowlist);
        if (content.IsFailure)
        {
            return Result<ClientDossier>.Failure(content.Error);
        }

        if (Status != DossierStatus.Current)
        {
            return Result<ClientDossier>.Failure(AgentsErrors.DossierInvalid);
        }

        Status = DossierStatus.Superseded;
        var successor = From(Guid.NewGuid(), WorkspaceId, content.Value, Version + 1, DossierStatus.Current);
        return Result<ClientDossier>.Success(successor);
    }

    /// <summary>
    /// Escolhe a revisão vigente: maior <see cref="Version"/> que não está <see cref="DossierStatus.Superseded"/>.
    /// </summary>
    /// <param name="versions">Revisões do mesmo workspace. A ordem não importa.</param>
    /// <returns>A vigente ou <see cref="AgentsErrors.DossierNotFound"/>.</returns>
    public static Result<ClientDossier> SelectCurrent(IEnumerable<ClientDossier>? versions)
    {
        ClientDossier? current = null;
        if (versions is not null)
        {
            foreach (var version in versions)
            {
                if (version is null || version.Status != DossierStatus.Current)
                {
                    continue;
                }

                if (current is null || version.Version > current.Version)
                {
                    current = version;
                }
            }
        }

        return current is null
            ? Result<ClientDossier>.Failure(AgentsErrors.DossierNotFound)
            : Result<ClientDossier>.Success(current);
    }

    private static ClientDossier From(Guid id, Guid workspaceId, DossierContent content, int version, DossierStatus status) =>
        new(
            id,
            workspaceId,
            content.SiteUrl,
            content.Offer,
            content.Icp,
            content.MonthlyMediaBudget,
            content.Channels,
            content.Market,
            content.Restrictions,
            content.DestinationHostAllowlist,
            version,
            status);

    private static Result<DossierContent> Compose(
        string? siteUrl,
        string? offer,
        string? icp,
        decimal monthlyMediaBudget,
        IReadOnlyList<AcquisitionChannel>? channels,
        string? country,
        string? city,
        IReadOnlyList<string>? forbiddenTerms,
        IReadOnlyList<string>? competitors,
        IReadOnlyList<string>? disallowedClaims,
        IReadOnlyList<string>? destinationHostAllowlist)
    {
        var normalizedUrl = NormalizeSiteUrl(siteUrl);
        if (normalizedUrl.IsFailure)
        {
            return Result<DossierContent>.Failure(normalizedUrl.Error);
        }

        var normalizedOffer = RequireText(offer, DossierLimits.MaxOfferLength);
        if (normalizedOffer.IsFailure)
        {
            return Result<DossierContent>.Failure(normalizedOffer.Error);
        }

        var normalizedIcp = RequireText(icp, DossierLimits.MaxIcpLength);
        if (normalizedIcp.IsFailure)
        {
            return Result<DossierContent>.Failure(normalizedIcp.Error);
        }

        if (monthlyMediaBudget < 0)
        {
            return Result<DossierContent>.Failure(AgentsErrors.DossierInvalid);
        }

        var normalizedChannels = NormalizeChannels(channels);
        if (normalizedChannels.IsFailure)
        {
            return Result<DossierContent>.Failure(normalizedChannels.Error);
        }

        var market = DossierMarket.Create(country, city);
        if (market.IsFailure)
        {
            return Result<DossierContent>.Failure(market.Error);
        }

        var restrictions = DossierRestrictions.Create(forbiddenTerms, competitors, disallowedClaims);
        if (restrictions.IsFailure)
        {
            return Result<DossierContent>.Failure(restrictions.Error);
        }

        var allowlist = NormalizeAllowlist(destinationHostAllowlist);
        if (allowlist.IsFailure)
        {
            return Result<DossierContent>.Failure(allowlist.Error);
        }

        return Result<DossierContent>.Success(new DossierContent(
            normalizedUrl.Value,
            normalizedOffer.Value,
            normalizedIcp.Value,
            monthlyMediaBudget,
            normalizedChannels.Value,
            market.Value,
            restrictions.Value,
            allowlist.Value));
    }

    private static Result<IReadOnlyList<string>> NormalizeAllowlist(IReadOnlyList<string>? hosts)
    {
        if (hosts is null)
        {
            return Result<IReadOnlyList<string>>.Success([]);
        }

        if (hosts.Count > DossierLimits.MaxDestinationHostAllowlistItems)
        {
            return Result<IReadOnlyList<string>>.Failure(AgentsErrors.DossierInvalid);
        }

        var normalized = new List<string>(hosts.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var host in hosts)
        {
            if (string.IsNullOrWhiteSpace(host))
            {
                return Result<IReadOnlyList<string>>.Failure(AgentsErrors.DossierInvalid);
            }

            var trimmed = host.Trim().TrimEnd('.').ToLowerInvariant();
            if (trimmed.Length == 0
                || trimmed.Length > DossierLimits.MaxDestinationHostLength
                || trimmed.Contains('/', StringComparison.Ordinal)
                || trimmed.Contains(':', StringComparison.Ordinal)
                || Uri.CheckHostName(trimmed) == UriHostNameType.Unknown
                || !seen.Add(trimmed))
            {
                return Result<IReadOnlyList<string>>.Failure(AgentsErrors.DossierInvalid);
            }

            normalized.Add(trimmed);
        }

        return Result<IReadOnlyList<string>>.Success(normalized);
    }

    private static Result<string> NormalizeSiteUrl(string? siteUrl)
    {
        if (string.IsNullOrWhiteSpace(siteUrl))
        {
            return Result<string>.Failure(AgentsErrors.DossierInvalid);
        }

        var trimmed = siteUrl.Trim();
        if (trimmed.Length > DossierLimits.MaxSiteUrlLength
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrEmpty(uri.Host))
        {
            return Result<string>.Failure(AgentsErrors.DossierInvalid);
        }

        return Result<string>.Success(trimmed);
    }

    private static Result<string> RequireText(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Result<string>.Failure(AgentsErrors.DossierInvalid);
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            return Result<string>.Failure(AgentsErrors.DossierInvalid);
        }

        return Result<string>.Success(trimmed);
    }

    private static Result<IReadOnlyList<AcquisitionChannel>> NormalizeChannels(IReadOnlyList<AcquisitionChannel>? channels)
    {
        if (channels is null)
        {
            return Result<IReadOnlyList<AcquisitionChannel>>.Failure(AgentsErrors.DossierInvalid);
        }

        var normalized = new List<AcquisitionChannel>(channels.Count);
        var seen = new HashSet<AcquisitionChannel>();
        foreach (var channel in channels)
        {
            if (!Enum.IsDefined(channel) || !seen.Add(channel))
            {
                return Result<IReadOnlyList<AcquisitionChannel>>.Failure(AgentsErrors.DossierInvalid);
            }

            normalized.Add(channel);
        }

        return Result<IReadOnlyList<AcquisitionChannel>>.Success(normalized);
    }

    private sealed record DossierContent(
        string SiteUrl,
        string Offer,
        string Icp,
        decimal MonthlyMediaBudget,
        IReadOnlyList<AcquisitionChannel> Channels,
        DossierMarket Market,
        DossierRestrictions Restrictions,
        IReadOnlyList<string> DestinationHostAllowlist);
}
