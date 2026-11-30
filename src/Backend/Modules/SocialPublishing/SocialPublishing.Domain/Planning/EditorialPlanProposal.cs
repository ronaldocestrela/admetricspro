using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Domain.Planning;

/// <summary>
/// Slot proposto pelo agente de planejamento, antes da conversão para <see cref="EditorialSlot"/>.
/// </summary>
/// <param name="LocalDate">Data civil no fuso do workspace.</param>
/// <param name="Pillar">Pilar editorial.</param>
/// <param name="Platform">Rede sugerida.</param>
/// <param name="Format">Formato sugerido.</param>
public sealed record EditorialPlanProposalSlot(
    DateOnly LocalDate,
    ContentPillar Pillar,
    OrganicPlatform Platform,
    OrganicPostFormat Format);

/// <summary>
/// Proposta estruturada de cronograma retornada pelo agente de planejamento.
/// </summary>
/// <param name="Slots">Lista de slots propostos.</param>
public sealed record EditorialPlanProposal(IReadOnlyList<EditorialPlanProposalSlot> Slots);