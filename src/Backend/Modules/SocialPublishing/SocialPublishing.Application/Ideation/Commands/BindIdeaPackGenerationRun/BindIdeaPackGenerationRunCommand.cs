using BuildingBlocks.Application.Messaging;

namespace SocialPublishing.Application.Ideation.Commands.BindIdeaPackGenerationRun;

/// <summary>
/// Vincula a corrida enfileirada ao pedido de geração. Sem RBAC de usuário: o host chama depois do enqueue.
/// </summary>
/// <param name="GenerationId">Pedido persistido.</param>
/// <param name="RunId">Corrida da plataforma.</param>
public sealed record BindIdeaPackGenerationRunCommand(Guid GenerationId, Guid RunId) : ICommand;
