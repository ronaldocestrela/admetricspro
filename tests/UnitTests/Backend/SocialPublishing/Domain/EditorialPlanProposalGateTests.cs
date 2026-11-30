using FluentAssertions;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Planning;
using SocialPublishing.Domain.Posts;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Domain;

/// <summary>
/// Testes do <see cref="EditorialPlanProposalGate"/>.
/// </summary>
public sealed class EditorialPlanProposalGateTests
{
    private const string SaoPaulo = "America/Sao_Paulo";

    /// <summary>
    /// Proposta alinhada ao planner deve ser aceita.
    /// </summary>
    [Fact]
    public void Accept_ComPropostaEquivalenteAoPlanner_DeveAceitar()
    {
        var profile = CreateProfile(40, 20, 25, 15);
        var start = new DateOnly(2026, 11, 2);
        var end = new DateOnly(2026, 11, 6);
        var plan = EditorialCalendarPlanner.Plan(profile, start, end, SaoPaulo, 5, 0);
        plan.IsSuccess.Should().BeTrue();

        var proposal = new EditorialPlanProposal(
            plan.Value.Select(s => new EditorialPlanProposalSlot(s.LocalDate, s.Pillar, s.Platform, s.Format)).ToList());

        var connected = new HashSet<OrganicPlatform>
        {
            OrganicPlatform.Instagram,
            OrganicPlatform.FacebookPage,
            OrganicPlatform.TikTok,
        };

        var result = EditorialPlanProposalGate.Accept(
            profile,
            start,
            end,
            SaoPaulo,
            postsPerWeek: 5,
            connected,
            proposal);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(5);
    }

    /// <summary>
    /// Contagem de pilares fora dos pesos deve ser rejeitada.
    /// </summary>
    [Fact]
    public void Accept_ComPilaresForaDosPesos_DeveRetornarPlanProposalRejected()
    {
        var profile = CreateProfile(40, 20, 25, 15);
        var start = new DateOnly(2026, 11, 2);
        var end = new DateOnly(2026, 11, 6);
        var slots = new List<EditorialPlanProposalSlot>();
        for (var i = 0; i < 5; i++)
        {
            slots.Add(new EditorialPlanProposalSlot(start.AddDays(i), ContentPillar.Authority, OrganicPlatform.Instagram, OrganicPostFormat.FeedImage));
        }

        var result = EditorialPlanProposalGate.Accept(
            profile,
            start,
            end,
            SaoPaulo,
            5,
            new HashSet<OrganicPlatform> { OrganicPlatform.Instagram },
            new EditorialPlanProposal(slots));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.PlanProposalRejected.Code);
    }

    /// <summary>
    /// Rede sem conexão ativa deve ser rejeitada.
    /// </summary>
    [Fact]
    public void Accept_ComRedeSemConexao_DeveRetornarPlanProposalRejected()
    {
        var profile = CreateProfile(40, 20, 25, 15);
        var start = new DateOnly(2026, 11, 2);
        var end = new DateOnly(2026, 11, 6);
        var plan = EditorialCalendarPlanner.Plan(profile, start, end, SaoPaulo, 5, 0).Value;
        var proposal = new EditorialPlanProposal(
            plan.Select(s => new EditorialPlanProposalSlot(s.LocalDate, s.Pillar, s.Platform, s.Format)).ToList());

        var result = EditorialPlanProposalGate.Accept(
            profile,
            start,
            end,
            SaoPaulo,
            5,
            new HashSet<OrganicPlatform> { OrganicPlatform.Instagram },
            proposal);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.PlanProposalRejected.Code);
    }

    /// <summary>
    /// Data fora do intervalo deve ser rejeitada.
    /// </summary>
    [Fact]
    public void Accept_ComDataForaDoIntervalo_DeveRetornarPlanProposalRejected()
    {
        var profile = CreateProfile(40, 20, 25, 15);
        var start = new DateOnly(2026, 11, 2);
        var end = new DateOnly(2026, 11, 6);
        var plan = EditorialCalendarPlanner.Plan(profile, start, end, SaoPaulo, 5, 0).Value;
        var slots = plan
            .Select(s => new EditorialPlanProposalSlot(s.LocalDate, s.Pillar, s.Platform, s.Format))
            .ToList();
        slots[0] = slots[0] with { LocalDate = start.AddDays(-1) };

        var result = EditorialPlanProposalGate.Accept(
            profile,
            start,
            end,
            SaoPaulo,
            5,
            AllPlatforms(),
            new EditorialPlanProposal(slots));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.PlanProposalRejected.Code);
    }

    /// <summary>
    /// Dois Sale em dias civis consecutivos deve ser rejeitado.
    /// </summary>
    [Fact]
    public void Accept_ComSaleEmDiasConsecutivos_DeveRetornarPlanProposalRejected()
    {
        var profile = CreateProfile(20, 40, 20, 20);
        var start = new DateOnly(2026, 11, 2);
        var end = new DateOnly(2026, 11, 8);

        var slots = new List<EditorialPlanProposalSlot>
        {
            new(start, ContentPillar.Sale, OrganicPlatform.Instagram, OrganicPostFormat.FeedImage),
            new(start.AddDays(1), ContentPillar.Sale, OrganicPlatform.FacebookPage, OrganicPostFormat.FeedImage),
            new(start.AddDays(2), ContentPillar.Authority, OrganicPlatform.Instagram, OrganicPostFormat.FeedImage),
            new(start.AddDays(3), ContentPillar.Connection, OrganicPlatform.Instagram, OrganicPostFormat.FeedImage),
            new(start.AddDays(4), ContentPillar.SocialProof, OrganicPlatform.Instagram, OrganicPostFormat.FeedImage),
        };

        var result = EditorialPlanProposalGate.Accept(
            profile,
            start,
            end,
            SaoPaulo,
            5,
            AllPlatforms(),
            new EditorialPlanProposal(slots));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.PlanProposalRejected.Code);
    }

    private static BrandVoiceProfile CreateProfile(int authority, int sale, int connection, int socialProof) =>
        BrandVoiceProfile.Create(
            Guid.NewGuid(),
            "Tom",
            "Persona",
            ["https://example.com"],
            [],
            EmojiPolicy.Allowed,
            20,
            authority,
            sale,
            connection,
            socialProof).Value;

    private static HashSet<OrganicPlatform> AllPlatforms() =>
        [OrganicPlatform.Instagram, OrganicPlatform.FacebookPage, OrganicPlatform.TikTok];
}