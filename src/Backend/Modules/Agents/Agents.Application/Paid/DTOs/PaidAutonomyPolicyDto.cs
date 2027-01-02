using System.Text.Json.Serialization;
using Agents.Domain.Paid;

namespace Agents.Application.Paid.DTOs;

/// <summary>
/// Política de autonomia paga exposta pela API.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="Mode">Modo vigente.</param>
/// <param name="BudgetFloorPercent">Piso percentual do orçamento diário aprovado.</param>
public sealed record PaidAutonomyPolicyDto(
    Guid WorkspaceId,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PaidAutonomyMode>))]
    PaidAutonomyMode Mode,
    decimal BudgetFloorPercent)
{
    /// <summary>
    /// Projeta o agregado para o contrato da API.
    /// </summary>
    /// <param name="policy">Política persistida ou o padrão de fábrica.</param>
    /// <returns>DTO da política.</returns>
    public static PaidAutonomyPolicyDto From(PaidAutonomyPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        return new PaidAutonomyPolicyDto(policy.WorkspaceId, policy.Mode, policy.BudgetFloorPercent);
    }
}
