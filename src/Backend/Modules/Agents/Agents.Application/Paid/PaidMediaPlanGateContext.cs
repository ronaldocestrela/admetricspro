using Agents.Domain.Dossiers;

namespace Agents.Application.Paid;

/// <summary>
/// Entrada do gate do plano: dossiê, moeda, conexão e tetos injetados pelo host.
/// </summary>
/// <param name="WorkspaceId">Workspace do plano.</param>
/// <param name="Dossier">Dossiê vigente.</param>
/// <param name="WorkspaceCurrency">Moeda ISO do workspace ou da conta conectada.</param>
/// <param name="AccountConnected">Se a conta da rede está conectada agora.</param>
/// <param name="DaysInMonth">Dias do intervalo mensal.</param>
/// <param name="DossierMonthlyCap">Teto mensal do dossiê.</param>
/// <param name="WorkspaceMonthlyCap">Teto mensal do workspace, ou nulo.</param>
public sealed record PaidMediaPlanGateContext(
    Guid WorkspaceId,
    ClientDossier Dossier,
    string WorkspaceCurrency,
    bool AccountConnected,
    int DaysInMonth,
    decimal DossierMonthlyCap,
    decimal? WorkspaceMonthlyCap);
