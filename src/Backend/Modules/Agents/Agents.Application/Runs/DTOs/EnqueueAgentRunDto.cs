using Agents.Domain.Runs;

namespace Agents.Application.Runs.DTOs;

/// <summary>
/// Snapshot devolvido ao enfileirar ou ao reencontrar uma execução já sucedida.
/// </summary>
/// <param name="RunId">Identificador da execução vigente para a chave.</param>
/// <param name="Status">Status atual dessa execução.</param>
/// <param name="Attempt">Número da tentativa gravado na linha.</param>
public sealed record EnqueueAgentRunDto(Guid RunId, AgentRunStatus Status, int Attempt);
