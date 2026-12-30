namespace SocialPublishing.Application.Ideation.DTOs;

/// <summary>
/// Resposta do POST de geração: a corrida enfileirada.
/// </summary>
/// <param name="RunId">Identificador da corrida.</param>
/// <param name="Status">Status atual da corrida.</param>
/// <param name="Attempt">Tentativa gravada.</param>
/// <param name="PackId">Pacote já persistido quando a corrida concluiu no processo.</param>
public sealed record IdeaPackGenerationAcceptedDto(
    Guid RunId,
    string Status,
    int Attempt,
    Guid? PackId);
