using BuildingBlocks.Application.Messaging;
using SocialPublishing.Application.Ideation.DTOs;

namespace SocialPublishing.Application.Ideation.Commands.DecideIdeaPack;

/// <summary>
/// Aplica a decisão do cliente ou da agência sobre o pacote pendente.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="PackId">Pacote alvo.</param>
/// <param name="Decision">Aprovar, recusar ou pedir ajuste.</param>
/// <param name="Comment">Comentário obrigatório em recusa e ajuste.</param>
/// <param name="FromPublicPortal">Quando verdadeiro, a decisão veio do token anônimo.</param>
public sealed record DecideIdeaPackCommand(
    Guid WorkspaceId,
    Guid PackId,
    IdeaPackDecision Decision,
    string? Comment,
    bool FromPublicPortal) : ICommand<IdeaPackMutationDto>;
