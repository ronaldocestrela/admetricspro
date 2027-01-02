namespace Agents.Domain.Paid;

/// <summary>
/// Teto mensal efetivo: o mais restrito entre os valores informados.
/// </summary>
public static class PaidBudgetCeiling
{
    /// <summary>
    /// Escolhe o menor teto positivo ou zero entre o dossiê e os tetos injetados.
    /// Teto nulo é ignorado. Zero no dossiê permanece zero.
    /// </summary>
    /// <param name="dossierMonthlyCap">Orçamento mensal do dossiê.</param>
    /// <param name="workspaceMonthlyCap">Teto mensal do workspace, quando o host informar.</param>
    /// <returns>O teto mais restrito.</returns>
    public static decimal MostRestrictive(decimal dossierMonthlyCap, decimal? workspaceMonthlyCap)
    {
        if (workspaceMonthlyCap is null)
        {
            return dossierMonthlyCap;
        }

        return Math.Min(dossierMonthlyCap, workspaceMonthlyCap.Value);
    }
}
