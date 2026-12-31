using BuildingBlocks.Application.Messaging;

namespace Agents.Application.Handoffs.Commands.OpenIdeaPackMediaHandoffs;

/// <summary>
/// Grava handoffs de imagem e vídeo após a aprovação do pacote. Não enfileira corrida.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="SourceProposalId">Proposta da corrida de ideação ou identificador do pacote.</param>
/// <param name="IncludeImage">Há ideia ativa de imagem.</param>
/// <param name="IncludeVideo">Há ideia ativa de vídeo.</param>
public sealed record OpenIdeaPackMediaHandoffsCommand(
    Guid WorkspaceId,
    Guid SourceProposalId,
    bool IncludeImage,
    bool IncludeVideo) : ICommand;
