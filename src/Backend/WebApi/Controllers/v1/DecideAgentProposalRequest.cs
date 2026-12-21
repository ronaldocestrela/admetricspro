namespace WebApi.Controllers.v1;

/// <summary>
/// Corpo opcional da decisão humana sobre uma proposta de agente.
/// </summary>
/// <param name="Comment">Comentário da decisão. Obrigatório na recusa; opcional na aprovação.</param>
public sealed record DecideAgentProposalRequest(string? Comment);
