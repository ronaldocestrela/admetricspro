using BuildingBlocks.Application.Messaging;
using SocialPublishing.Application.Ideation.DTOs;

namespace SocialPublishing.Application.Ideation.Commands.DecidePublicIdeaPack;

/// <summary>
/// Decisão anônima do pacote via token do portal.
/// </summary>
/// <param name="PlainToken">Token opaco da URL.</param>
/// <param name="PackId">Pacote alvo.</param>
/// <param name="Decision">Aprovar, recusar ou pedir ajuste.</param>
/// <param name="Comment">Comentário obrigatório em recusa e ajuste.</param>
public sealed record DecidePublicIdeaPackCommand(
    string PlainToken,
    Guid PackId,
    IdeaPackDecision Decision,
    string? Comment) : ICommand<IdeaPackMutationDto>;
