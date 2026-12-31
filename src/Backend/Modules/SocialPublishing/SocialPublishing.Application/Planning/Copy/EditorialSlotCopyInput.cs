using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Application.Planning.Copy;

/// <summary>
/// Dados mínimos de um slot editorial para montagem de brief de cópia.
/// </summary>
/// <param name="LocalDate">Data civil do slot no fuso do workspace.</param>
/// <param name="Pillar">Pilar editorial.</param>
/// <param name="Platform">Rede de publicação.</param>
/// <param name="Format">Formato sugerido.</param>
/// <param name="IdeaHook">Gancho da ideia aprovada.</param>
/// <param name="IdeaCta">CTA da ideia aprovada.</param>
/// <param name="IdeaScript">Roteiro ou slides em texto.</param>
/// <param name="IdeaVisualDirection">Direção visual da ideia.</param>
public sealed record EditorialSlotCopyInput(
    DateOnly LocalDate,
    ContentPillar Pillar,
    OrganicPlatform Platform,
    OrganicPostFormat Format,
    string? IdeaHook = null,
    string? IdeaCta = null,
    string? IdeaScript = null,
    string? IdeaVisualDirection = null);
