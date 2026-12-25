using BuildingBlocks.Application.Messaging;

namespace Agents.Application.Runs.Commands.ExecuteAgentRun;

/// <summary>
/// Executa uma corrida já enfileirada. O consumidor traduz <c>agents.run.requested.v1</c> neste comando.
/// </summary>
/// <param name="RunId">Identificador da execução persistida.</param>
public sealed record ExecuteAgentRunCommand(Guid RunId) : ICommand;
