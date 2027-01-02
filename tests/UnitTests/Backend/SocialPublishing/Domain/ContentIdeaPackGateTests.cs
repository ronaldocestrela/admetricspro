using FluentAssertions;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Planning;
using SocialPublishing.Domain.Posts;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Domain;

/// <summary>
/// Testes do gate de pacote de ideias alinhado à estratégia.
/// </summary>
public sealed class ContentIdeaPackGateTests
{
    private static readonly Guid StrategyId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
    private static readonly DateOnly Start = new(2026, 11, 2);
    private static readonly DateOnly End = new(2026, 11, 6);

    /// <summary>
    /// Pacote com pilares, datas e citações válidas deve ser aceito.
    /// </summary>
    [Fact]
    public void Accept_PacoteValido_DeveAceitar()
    {
        var profile = CreateProfile(40, 20, 25, 15, []);
        var proposal = ValidProposal();

        var result = ContentIdeaPackGate.Accept(
            profile,
            dossierForbiddenTerms: [],
            Start,
            End,
            postsPerWeek: 5,
            AllPlatforms(),
            StrategyId,
            AllowedCitations(),
            proposal);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(5);
    }

    /// <summary>
    /// Data fora do intervalo deve recusar o pacote.
    /// </summary>
    [Fact]
    public void Accept_DataForaDoIntervalo_DeveRetornarIdeaPackInvalid()
    {
        var profile = CreateProfile(40, 20, 25, 15, []);
        var ideas = ValidProposal().Ideas.ToList();
        ideas[0] = ideas[0] with { LocalDate = Start.AddDays(-1) };

        var result = Accept(profile, new ContentIdeaPackProposal(ideas));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
    }

    /// <summary>
    /// Contagem de pilares fora dos pesos do Brand Voice deve recusar o pacote.
    /// </summary>
    [Fact]
    public void Accept_PilaresForaDosPesos_DeveRetornarIdeaPackInvalid()
    {
        var profile = CreateProfile(40, 20, 25, 15, []);
        var ideas = Enumerable.Range(0, 5)
            .Select(i => FeedIdea(Start.AddDays(i), ContentPillar.Authority, "plan.d30.0"))
            .ToList();

        var result = Accept(profile, new ContentIdeaPackProposal(ideas));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
    }

    /// <summary>
    /// Dois pilares Sale em dias adjacentes devem recusar o pacote.
    /// </summary>
    [Fact]
    public void Accept_SaleEmDiasAdjacentes_DeveRetornarIdeaPackInvalid()
    {
        var profile = CreateProfile(20, 40, 20, 20, []);
        var ideas = new List<ContentIdeaProposal>
        {
            FeedIdea(Start, ContentPillar.Sale, "plan.d30.0"),
            FeedIdea(Start.AddDays(1), ContentPillar.Sale, "plan.d30.0"),
            FeedIdea(Start.AddDays(2), ContentPillar.Authority, "plan.d30.0"),
            FeedIdea(Start.AddDays(3), ContentPillar.Connection, "plan.d30.0"),
            FeedIdea(Start.AddDays(4), ContentPillar.SocialProof, "plan.d30.0"),
        };

        var result = Accept(profile, new ContentIdeaPackProposal(ideas));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
    }

    /// <summary>
    /// Mais ideias numa semana ISO do que postsPerWeek deve recusar o pacote.
    /// </summary>
    [Fact]
    public void Accept_AcimaDePostsPerWeek_DeveRetornarIdeaPackInvalid()
    {
        var profile = CreateProfile(40, 20, 25, 15, []);
        var ideas = ValidProposal().Ideas.ToList();
        ideas.Add(FeedIdea(Start, ContentPillar.Authority, "plan.d30.0"));

        var result = ContentIdeaPackGate.Accept(
            profile,
            [],
            Start,
            End,
            postsPerWeek: 5,
            AllPlatforms(),
            StrategyId,
            AllowedCitations(),
            new ContentIdeaPackProposal(ideas));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
    }

    /// <summary>
    /// Citação que não existe na estratégia vigente deve recusar o pacote.
    /// </summary>
    [Fact]
    public void Accept_CitacaoDesconhecida_DeveRetornarIdeaPackInvalid()
    {
        var profile = CreateProfile(40, 20, 25, 15, []);
        var ideas = ValidProposal().Ideas.ToList();
        ideas[0] = ideas[0] with { StrategyCitation = "plan.d30.99" };

        var result = Accept(profile, new ContentIdeaPackProposal(ideas));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
    }

    /// <summary>
    /// Termo proibido do dossiê no gancho deve recusar o pacote.
    /// </summary>
    [Fact]
    public void Accept_TermoProibidoDoDossie_DeveRetornarIdeaPackInvalid()
    {
        var profile = CreateProfile(40, 20, 25, 15, []);
        var ideas = ValidProposal().Ideas.ToList();
        ideas[0] = ideas[0] with { Hook = "Oferta milagrosa" };

        var result = ContentIdeaPackGate.Accept(
            profile,
            dossierForbiddenTerms: ["milagrosa"],
            Start,
            End,
            5,
            AllPlatforms(),
            StrategyId,
            AllowedCitations(),
            new ContentIdeaPackProposal(ideas));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
    }

    /// <summary>
    /// StrategyProposalId diferente da vigente deve recusar o pacote.
    /// </summary>
    [Fact]
    public void Accept_StrategyProposalIdDivergente_DeveRetornarIdeaPackInvalid()
    {
        var profile = CreateProfile(40, 20, 25, 15, []);
        var ideas = ValidProposal().Ideas.ToList();
        ideas[0] = ideas[0] with { StrategyProposalId = Guid.NewGuid() };

        var result = Accept(profile, new ContentIdeaPackProposal(ideas));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
    }

    /// <summary>
    /// Chaves de citação derivadas do plano e das mensagens devem ser estáveis.
    /// </summary>
    [Fact]
    public void StrategyCitationKeys_DeveExporPlanoEMensagens()
    {
        var keys = StrategyCitationKeys.FromPlanCounts(d30: 2, d60: 1, d90: 1);

        keys.Should().Contain(["plan.d30.0", "plan.d30.1", "plan.d60.0", "plan.d90.0"]);
        keys.Should().Contain(["message.attract", "message.capture", "message.convert"]);
        keys.Should().NotContain("plan.d30.2");
    }

    private static ResultAccept Accept(BrandVoiceProfile profile, ContentIdeaPackProposal proposal) =>
        new(ContentIdeaPackGate.Accept(
            profile,
            [],
            Start,
            End,
            5,
            AllPlatforms(),
            StrategyId,
            AllowedCitations(),
            proposal));

    private readonly record struct ResultAccept(BuildingBlocks.Domain.Primitives.Result<IReadOnlyList<ContentIdea>> Inner)
    {
        public bool IsSuccess => Inner.IsSuccess;
        public bool IsFailure => Inner.IsFailure;
        public BuildingBlocks.Domain.Primitives.Error Error => Inner.Error;
        public IReadOnlyList<ContentIdea> Value => Inner.Value;
    }

    private static ContentIdeaPackProposal ValidProposal()
    {
        var profile = CreateProfile(40, 20, 25, 15, []);
        var expected = EditorialCalendarPlanner.ComputeExpectedPillarCounts(5, profile.PillarWeights);
        var pillars = new List<ContentPillar>();
        foreach (ContentPillar pillar in Enum.GetValues<ContentPillar>())
        {
            for (var i = 0; i < expected[pillar]; i++)
            {
                pillars.Add(pillar);
            }
        }

        var ideas = new List<ContentIdeaProposal>();
        for (var i = 0; i < 5; i++)
        {
            ideas.Add(FeedIdea(Start.AddDays(i), pillars[i], "plan.d30.0"));
        }

        return new ContentIdeaPackProposal(ideas);
    }

    private static ContentIdeaProposal FeedIdea(DateOnly date, ContentPillar pillar, string citation) =>
        new(
            date,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            pillar,
            "Gancho",
            "Ângulo",
            "CTA",
            StrategyId,
            citation,
            "Direção visual",
            Scenes: null,
            Slides: null);

    private static BrandVoiceProfile CreateProfile(
        int authority,
        int sale,
        int connection,
        int socialProof,
        IEnumerable<string> forbidden) =>
        BrandVoiceProfile.Create(
            Guid.NewGuid(),
            "Tom",
            "Persona",
            ["https://example.com"],
            forbidden,
            EmojiPolicy.Allowed,
            20,
            authority,
            sale,
            connection,
            socialProof).Value;

    private static HashSet<OrganicPlatform> AllPlatforms() =>
        [OrganicPlatform.Instagram, OrganicPlatform.FacebookPage, OrganicPlatform.TikTok];

    private static HashSet<string> AllowedCitations() =>
        StrategyCitationKeys.FromPlanCounts(1, 1, 1).ToHashSet(StringComparer.Ordinal);
}
