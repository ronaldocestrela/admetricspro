using BuildingBlocks.Application.Messaging;
using SocialPublishing.Application.Planning.DTOs;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Application.Planning.Commands.GenerateSlotCopy;

/// <summary>
/// Comando para gerar legenda e hashtags para um slot editorial (sem persistir post).
/// </summary>
/// <param name="WorkspaceId">Workspace proprietário.</param>
/// <param name="LocalDate">Data civil do slot no fuso do workspace.</param>
/// <param name="UtcInstant">Instante UTC do slot.</param>
/// <param name="Pillar">Pilar editorial.</param>
/// <param name="Platform">Rede sugerida.</param>
/// <param name="Format">Formato sugerido.</param>
/// <param name="IdeaHook">Gancho da ideia aprovada, quando a cópia nasce do pacote.</param>
/// <param name="IdeaCta">CTA da ideia aprovada.</param>
/// <param name="IdeaScript">Roteiro ou slides da ideia, em texto.</param>
/// <param name="IdeaVisualDirection">Direção visual da ideia.</param>
/// <remarks>
/// Comando interno: o caller autenticado já passou por <c>social.copilot.generate</c>
/// ou a materialização nasceu da decisão anônima do portal.
/// </remarks>
public sealed record GenerateSlotCopyCommand(
    Guid WorkspaceId,
    DateOnly LocalDate,
    DateTime UtcInstant,
    ContentPillar Pillar,
    OrganicPlatform Platform,
    OrganicPostFormat Format,
    string? IdeaHook = null,
    string? IdeaCta = null,
    string? IdeaScript = null,
    string? IdeaVisualDirection = null) : ICommand<GeneratedCopyDto>;
