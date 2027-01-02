using Agents.Domain;
using Agents.Domain.Dossiers;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;

namespace UnitTests.Backend.Agents.Domain;

/// <summary>
/// Testes unitários do contrato, da versão e da vigência de <see cref="ClientDossier"/>.
/// </summary>
public sealed class ClientDossierTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");

    private const string SiteUrl = "https://cliente.example/oferta";
    private const string Offer = "Consultoria de tráfego pago";
    private const string Icp = "Agências de médio porte no Brasil";
    private const decimal MonthlyMediaBudget = 5000m;
    private const string Country = "Brasil";
    private const string City = "São Paulo";

    /// <summary>
    /// Valida que a primeira revisão nasce vigente, com o contrato aparado e o caminho da URL intacto.
    /// </summary>
    [Fact]
    public void Create_ComDadosValidos_DeveNascerNaVersao1Vigente()
    {
        var result = ClientDossier.Create(
            WorkspaceId,
            "  HTTPS://cliente.example/oferta  ",
            "  Consultoria de tráfego pago  ",
            "  Agências de médio porte no Brasil  ",
            MonthlyMediaBudget,
            [AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds],
            "  Brasil  ",
            "  São Paulo  ",
            ["  Garantido  "],
            ["  Concorrente A  "],
            ["  Resultado em 7 dias  "]);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().NotBe(Guid.Empty);
        result.Value.WorkspaceId.Should().Be(WorkspaceId);
        result.Value.Version.Should().Be(1);
        result.Value.Status.Should().Be(DossierStatus.Current);
        result.Value.SiteUrl.Should().Be("HTTPS://cliente.example/oferta");
        result.Value.Offer.Should().Be(Offer);
        result.Value.Icp.Should().Be(Icp);
        result.Value.MonthlyMediaBudget.Should().Be(MonthlyMediaBudget);
        result.Value.Channels.Should().Equal(AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds);
        result.Value.Market.Country.Should().Be(Country);
        result.Value.Market.City.Should().Be(City);
        result.Value.Restrictions.ForbiddenTerms.Should().Equal("Garantido");
        result.Value.Restrictions.Competitors.Should().Equal("Concorrente A");
        result.Value.Restrictions.DisallowedClaims.Should().Equal("Resultado em 7 dias");
        result.Value.DestinationHostAllowlist.Should().BeEmpty();
    }

    /// <summary>
    /// Allowlist curta apara, baixa a caixa e aceita hosts distintos do site.
    /// </summary>
    [Fact]
    public void Create_ComAllowlistDeHosts_DeveNormalizar()
    {
        var result = ClientDossier.Create(
            WorkspaceId,
            SiteUrl,
            Offer,
            Icp,
            MonthlyMediaBudget,
            [AcquisitionChannel.MetaAds],
            Country,
            City,
            [],
            [],
            [],
            ["  LP.Cliente.Example  ", "captura.cliente.example"]);

        result.IsSuccess.Should().BeTrue();
        result.Value.DestinationHostAllowlist.Should().Equal("lp.cliente.example", "captura.cliente.example");
    }

    /// <summary>
    /// Allowlist acima do teto, com URL ou com duplicata falha o contrato.
    /// </summary>
    [Theory]
    [InlineData("https://lp.cliente.example")]
    [InlineData("lp.cliente.example/path")]
    public void Create_QuandoAllowlistInvalida_DeveRetornarDossierInvalid(string host)
    {
        var result = ClientDossier.Create(
            WorkspaceId,
            SiteUrl,
            Offer,
            Icp,
            MonthlyMediaBudget,
            [AcquisitionChannel.MetaAds],
            Country,
            City,
            [],
            [],
            [],
            [host]);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
    }

    /// <summary>
    /// Mais hosts do que o teto nomeado falha o contrato.
    /// </summary>
    [Fact]
    public void Create_QuandoAllowlistAcimaDoTeto_DeveRetornarDossierInvalid()
    {
        var hosts = Enumerable.Range(1, DossierLimits.MaxDestinationHostAllowlistItems + 1)
            .Select(index => $"h{index}.cliente.example")
            .ToArray();

        var result = ClientDossier.Create(
            WorkspaceId,
            SiteUrl,
            Offer,
            Icp,
            MonthlyMediaBudget,
            [AcquisitionChannel.MetaAds],
            Country,
            City,
            [],
            [],
            [],
            hosts);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
    }

    /// <summary>
    /// Valida que orçamento zero e lista vazia de canais permanecem no contrato.
    /// </summary>
    [Fact]
    public void Create_ComOrcamentoZeroECanaisVazios_DeveAceitar()
    {
        var result = ClientDossier.Create(
            WorkspaceId,
            SiteUrl,
            Offer,
            Icp,
            0m,
            [],
            Country,
            city: null,
            forbiddenTerms: null,
            competitors: null,
            disallowedClaims: null);

        result.IsSuccess.Should().BeTrue();
        result.Value.MonthlyMediaBudget.Should().Be(0m);
        result.Value.Channels.Should().BeEmpty();
        result.Value.Market.City.Should().BeNull();
        result.Value.Restrictions.ForbiddenTerms.Should().BeEmpty();
        result.Value.Restrictions.Competitors.Should().BeEmpty();
        result.Value.Restrictions.DisallowedClaims.Should().BeEmpty();
    }

    /// <summary>
    /// Valida que os sete canais do enum entram juntos na lista.
    /// </summary>
    [Fact]
    public void Create_ComTodosOsCanaisDoEnum_DeveAceitar()
    {
        AcquisitionChannel[] channels =
        [
            AcquisitionChannel.OrganicInstagram,
            AcquisitionChannel.OrganicFacebook,
            AcquisitionChannel.OrganicTikTok,
            AcquisitionChannel.MetaAds,
            AcquisitionChannel.GoogleAds,
            AcquisitionChannel.TikTokAds,
            AcquisitionChannel.MicrosoftAds,
        ];

        var result = CreateWith(channels: channels);

        result.IsSuccess.Should().BeTrue();
        result.Value.Channels.Should().Equal(channels);
    }

    /// <summary>
    /// Valida que workspace vazio recusa a criação.
    /// </summary>
    [Fact]
    public void Create_ComWorkspaceVazio_DeveRetornarWorkspaceRequired()
    {
        var result = CreateWith(workspaceId: Guid.Empty);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Valida que URL fora do esquema https, relativa ou vazia recusa o dossiê.
    /// </summary>
    [Theory]
    [InlineData("http://cliente.example/oferta")]
    [InlineData("/oferta")]
    [InlineData("   ")]
    [InlineData("https://")]
    public void Create_ComUrlForaDoContrato_DeveRetornarDossierInvalid(string siteUrl)
    {
        var result = CreateWith(siteUrl: siteUrl);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Valida que oferta ou ICP vazios recusam o dossiê.
    /// </summary>
    [Theory]
    [InlineData("   ", Icp)]
    [InlineData(Offer, "")]
    public void Create_ComOfertaOuIcpVazios_DeveRetornarDossierInvalid(string offer, string icp)
    {
        var result = CreateWith(offer: offer, icp: icp);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Valida que orçamento negativo recusa o dossiê.
    /// </summary>
    [Fact]
    public void Create_ComOrcamentoNegativo_DeveRetornarDossierInvalid()
    {
        var result = CreateWith(monthlyMediaBudget: -0.01m);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Valida que canal desconhecido, duplicado ou lista nula recusam o dossiê.
    /// </summary>
    [Fact]
    public void Create_ComCanalForaDoEnumOuDuplicadoOuNulo_DeveRetornarDossierInvalid()
    {
        var unknown = CreateWith(channels: [(AcquisitionChannel)999]);
        var duplicate = CreateWith(channels: [AcquisitionChannel.MetaAds, AcquisitionChannel.MetaAds]);
        var missing = ClientDossier.Create(
            WorkspaceId,
            SiteUrl,
            Offer,
            Icp,
            MonthlyMediaBudget,
            channels: null,
            Country,
            City,
            forbiddenTerms: null,
            competitors: null,
            disallowedClaims: null);

        unknown.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        duplicate.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        missing.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        missing.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Valida que país ausente recusa a praça, com ou sem cidade.
    /// </summary>
    [Theory]
    [InlineData("", null)]
    [InlineData("   ", City)]
    [InlineData(null, City)]
    public void Create_ComPaisAusente_DeveRetornarDossierInvalid(string? country, string? city)
    {
        var result = CreateWith(country: country, city: city);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
    }

    /// <summary>
    /// Valida que oferta, ICP, país, cidade, URL ou item de restrição acima do teto recusam o dossiê.
    /// </summary>
    [Fact]
    public void Create_AcimaDosTetos_DeveRetornarDossierInvalid()
    {
        var offer = CreateWith(offer: new string('a', DossierLimits.MaxOfferLength + 1));
        var icp = CreateWith(icp: new string('b', DossierLimits.MaxIcpLength + 1));
        var country = CreateWith(country: new string('c', DossierLimits.MaxMarketTextLength + 1));
        var city = CreateWith(city: new string('d', DossierLimits.MaxMarketTextLength + 1));
        var siteUrl = CreateWith(siteUrl: "https://cliente.example/" + new string('e', DossierLimits.MaxSiteUrlLength));
        var term = CreateWith(forbiddenTerms: [new string('f', DossierLimits.MaxRestrictionItemLength + 1)]);
        var tooMany = CreateWith(competitors: Enumerable.Range(1, DossierLimits.MaxRestrictionItems + 1).Select(i => $"c{i}").ToArray());

        offer.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        icp.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        country.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        city.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        siteUrl.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        term.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        tooMany.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
    }

    /// <summary>
    /// Valida que o teto exato de oferta, praça e restrição ainda passa.
    /// </summary>
    [Fact]
    public void Create_NoTetoExato_DeveAceitar()
    {
        var terms = Enumerable.Range(1, DossierLimits.MaxRestrictionItems)
            .Select(i => new string('t', DossierLimits.MaxRestrictionItemLength - 2) + i.ToString("00"))
            .ToArray();

        var result = CreateWith(
            offer: new string('a', DossierLimits.MaxOfferLength),
            icp: new string('b', DossierLimits.MaxIcpLength),
            country: new string('c', DossierLimits.MaxMarketTextLength),
            city: new string('d', DossierLimits.MaxMarketTextLength),
            forbiddenTerms: terms);

        result.IsSuccess.Should().BeTrue();
        result.Value.Offer.Should().HaveLength(DossierLimits.MaxOfferLength);
        result.Value.Market.Country.Should().HaveLength(DossierLimits.MaxMarketTextLength);
        result.Value.Market.City.Should().HaveLength(DossierLimits.MaxMarketTextLength);
        result.Value.Restrictions.ForbiddenTerms.Should().HaveCount(DossierLimits.MaxRestrictionItems);
    }

    /// <summary>
    /// Valida que item vazio ou duplicata na mesma lista de restrição recusam o dossiê.
    /// </summary>
    [Fact]
    public void Create_ComRestricaoVaziaOuDuplicada_DeveRetornarDossierInvalid()
    {
        var blank = CreateWith(disallowedClaims: ["   "]);
        var duplicate = CreateWith(forbiddenTerms: ["Foo", " foo "]);

        blank.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        duplicate.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        duplicate.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Valida que substituir gera a versão seguinte, marca a anterior e conserva o histórico.
    /// </summary>
    [Fact]
    public void Replace_EmVigente_DeveGerarNovaVersaoEManterHistorico()
    {
        var current = CreateDossier(offer: "Oferta v1");

        var result = current.Replace(
            "https://cliente.example/v2",
            "Oferta v2",
            Icp,
            8000m,
            [AcquisitionChannel.GoogleAds],
            Country,
            city: null,
            ["promessa"],
            ["Outro"],
            ["cura"]);

        result.IsSuccess.Should().BeTrue();
        current.Status.Should().Be(DossierStatus.Superseded);
        current.Version.Should().Be(1);
        current.Offer.Should().Be("Oferta v1");
        current.SiteUrl.Should().Be(SiteUrl);
        current.MonthlyMediaBudget.Should().Be(MonthlyMediaBudget);
        result.Value.Id.Should().NotBe(current.Id);
        result.Value.WorkspaceId.Should().Be(WorkspaceId);
        result.Value.Version.Should().Be(2);
        result.Value.Status.Should().Be(DossierStatus.Current);
        result.Value.SiteUrl.Should().Be("https://cliente.example/v2");
        result.Value.Offer.Should().Be("Oferta v2");
        result.Value.MonthlyMediaBudget.Should().Be(8000m);
        result.Value.Channels.Should().Equal(AcquisitionChannel.GoogleAds);
        result.Value.Market.City.Should().BeNull();
        result.Value.Restrictions.ForbiddenTerms.Should().Equal("promessa");
    }

    /// <summary>
    /// Valida que uma segunda substituição incrementa para a versão 3 e a vigente é essa revisão.
    /// </summary>
    [Fact]
    public void Replace_DuasVezes_DeveElegerAVersao3()
    {
        var first = CreateDossier();
        var second = first.Replace(SiteUrl, "Oferta v2", Icp, MonthlyMediaBudget, [AcquisitionChannel.MetaAds], Country, City, null, null, null).Value;
        var third = second.Replace(SiteUrl, "Oferta v3", Icp, MonthlyMediaBudget, [AcquisitionChannel.MetaAds], Country, City, null, null, null).Value;

        first.Status.Should().Be(DossierStatus.Superseded);
        second.Status.Should().Be(DossierStatus.Superseded);
        second.Version.Should().Be(2);
        third.Version.Should().Be(3);
        third.Status.Should().Be(DossierStatus.Current);

        var current = ClientDossier.SelectCurrent([third, first, second]);

        current.IsSuccess.Should().BeTrue();
        current.Value.Should().BeSameAs(third);
        current.Value.Offer.Should().Be("Oferta v3");
    }

    /// <summary>
    /// Valida que uma substituição inválida não marca a revisão atual como substituída.
    /// </summary>
    [Fact]
    public void Replace_ComPayloadInvalido_NaoDeveSuperseder()
    {
        var current = CreateDossier();

        var result = current.Replace(
            "http://cliente.example",
            Offer,
            Icp,
            MonthlyMediaBudget,
            [AcquisitionChannel.MetaAds],
            Country,
            City,
            null,
            null,
            null);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
        current.Status.Should().Be(DossierStatus.Current);
        current.Version.Should().Be(1);
        current.Offer.Should().Be(Offer);
        current.SiteUrl.Should().Be(SiteUrl);
    }

    /// <summary>
    /// Valida que substituir uma revisão já substituída não cria sucessora nem altera o histórico.
    /// </summary>
    [Fact]
    public void Replace_EmSuperseded_DeveRetornarDossierInvalid()
    {
        var current = CreateDossier();
        current.Replace(SiteUrl, "Oferta v2", Icp, MonthlyMediaBudget, [AcquisitionChannel.MetaAds], Country, City, null, null, null)
            .IsSuccess.Should().BeTrue();

        var result = current.Replace(SiteUrl, "Oferta v3", Icp, MonthlyMediaBudget, [AcquisitionChannel.MetaAds], Country, City, null, null, null);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierInvalid.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
        current.Status.Should().Be(DossierStatus.Superseded);
        current.Version.Should().Be(1);
        current.Offer.Should().Be(Offer);
    }

    /// <summary>
    /// Valida que a seleção devolve a revisão vigente isolada e falha quando não há nenhuma.
    /// </summary>
    [Fact]
    public void SelectCurrent_SemRevisaoVigente_DeveRetornarDossierNotFound()
    {
        var only = CreateDossier();
        var found = ClientDossier.SelectCurrent([only]);
        found.IsSuccess.Should().BeTrue();
        found.Value.Should().BeSameAs(only);

        only.Replace(SiteUrl, "Oferta v2", Icp, MonthlyMediaBudget, [AcquisitionChannel.MetaAds], Country, City, null, null, null)
            .IsSuccess.Should().BeTrue();

        var missing = ClientDossier.SelectCurrent([only]);
        var empty = ClientDossier.SelectCurrent([]);

        missing.IsFailure.Should().BeTrue();
        missing.Error.Code.Should().Be(AgentsErrors.DossierNotFound.Code);
        missing.Error.Type.Should().Be(ErrorType.NotFound);
        empty.Error.Code.Should().Be(AgentsErrors.DossierNotFound.Code);
        empty.Error.Type.Should().Be(ErrorType.NotFound);
    }

    private static Result<ClientDossier> CreateWith(
        Guid? workspaceId = null,
        string siteUrl = SiteUrl,
        string offer = Offer,
        string icp = Icp,
        decimal monthlyMediaBudget = MonthlyMediaBudget,
        IReadOnlyList<AcquisitionChannel>? channels = null,
        string? country = Country,
        string? city = City,
        IReadOnlyList<string>? forbiddenTerms = null,
        IReadOnlyList<string>? competitors = null,
        IReadOnlyList<string>? disallowedClaims = null)
    {
        return ClientDossier.Create(
            workspaceId ?? WorkspaceId,
            siteUrl,
            offer,
            icp,
            monthlyMediaBudget,
            channels ?? [AcquisitionChannel.MetaAds],
            country!,
            city,
            forbiddenTerms,
            competitors,
            disallowedClaims);
    }

    private static ClientDossier CreateDossier(string offer = Offer)
    {
        var result = CreateWith(offer: offer);
        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }
}
