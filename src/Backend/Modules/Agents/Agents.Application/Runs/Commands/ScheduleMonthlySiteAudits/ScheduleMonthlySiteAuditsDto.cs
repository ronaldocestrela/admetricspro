namespace Agents.Application.Runs.Commands.ScheduleMonthlySiteAudits;

/// <summary>
/// Resumo do ciclo mensal: corridas novas e kinds pulados.
/// </summary>
/// <param name="Enqueued">Quantidade de corridas novas gravadas neste ciclo.</param>
/// <param name="Skipped">Quantidade de kinds pulados por flag, cota, replay ou corrida ativa.</param>
public sealed record ScheduleMonthlySiteAuditsDto(int Enqueued, int Skipped);
