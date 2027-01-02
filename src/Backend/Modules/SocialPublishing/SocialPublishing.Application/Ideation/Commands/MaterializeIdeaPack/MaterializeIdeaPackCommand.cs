using BuildingBlocks.Application.Messaging;
using SocialPublishing.Application.Ideation.DTOs;

namespace SocialPublishing.Application.Ideation.Commands.MaterializeIdeaPack;

/// <summary>
/// Materializa rascunhos editoriais a partir de um pacote aprovado.
/// Sem atributo de permissão: o host dispara após a decisão do portal anônimo.
/// O retry autenticado usa <see cref="MaterializeIdeaPackByAgency.MaterializeIdeaPackByAgencyCommand"/>.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="PackId">Pacote aprovado.</param>
public sealed record MaterializeIdeaPackCommand(Guid WorkspaceId, Guid PackId) : ICommand<MaterializedIdeaPackDto>;
