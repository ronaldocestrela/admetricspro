namespace SocialPublishing.Application.Ideation.DTOs;

/// <summary>
/// Pedido de geração aceito, ainda sem corrida vinculada.
/// </summary>
/// <param name="GenerationId">Identificador do pedido, usado como hash da corrida.</param>
public sealed record AcceptedIdeaPackGenerationDto(Guid GenerationId);
