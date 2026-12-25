namespace Agents.Application.Status.DTOs;

/// <summary>
/// Resumo operacional do módulo Agents para um workspace.
/// </summary>
/// <param name="Runs">Quantidade de execuções persistidas no workspace.</param>
/// <param name="PendingApprovals">Quantidade de propostas aguardando aprovação.</param>
public sealed record AgentsModuleStatusDto(int Runs, int PendingApprovals);
