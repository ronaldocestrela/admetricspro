using BuildingBlocks.Application.Messaging;

namespace SocialPublishing.Application.Ideation.Commands.DiscardSocialIdeationPack;

/// <summary>
/// Remove o pacote órfão quando o gate da plataforma recusa a proposta depois do persist.
/// </summary>
/// <param name="RunId">Corrida que originou o pacote.</param>
public sealed record DiscardSocialIdeationPackCommand(Guid RunId) : ICommand;
