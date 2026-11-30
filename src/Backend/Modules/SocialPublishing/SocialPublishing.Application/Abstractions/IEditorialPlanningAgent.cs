using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Planning.Agent;

namespace SocialPublishing.Application.Abstractions;

/// <summary>
/// Porta para o agente especialista que propõe cronogramas editoriais estruturados.
/// </summary>
public interface IEditorialPlanningAgent
{
    /// <summary>
    /// Gera proposta de slots e justificativa a partir do dossiê do workspace.
    /// </summary>
    /// <param name="dossier">Contexto editorial consolidado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Proposta estruturada ou falha de transporte/provedor.</returns>
    Task<Result<EditorialPlanningAgentResult>> ProposeAsync(
        EditorialPlanningDossier dossier,
        CancellationToken cancellationToken = default);
}