using Agents.Application.Abstractions;
using Agents.Domain;
using Agents.Domain.Runs;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Proposals;

/// <summary>
/// Registro em memória dos gates de proposta por <see cref="AgentKind"/>.
/// </summary>
public sealed class ProposalGateRegistry : IProposalGateRegistry
{
    private readonly IReadOnlyDictionary<AgentKind, IProposalGate> _gates;

    /// <summary>
    /// Inicializa o registro com o mapa informado.
    /// </summary>
    /// <param name="gates">Gates indexados pelo kind. Kind ausente falha em <see cref="Resolve"/>.</param>
    public ProposalGateRegistry(IReadOnlyDictionary<AgentKind, IProposalGate> gates)
    {
        _gates = gates ?? throw new ArgumentNullException(nameof(gates));
    }

    /// <summary>
    /// Cria o registro da plataforma com o gate genérico para os dez kinds.
    /// O host substitui o kind <see cref="AgentKind.Seo"/> por <c>SeoProposalGate</c>.
    /// </summary>
    /// <returns>Registro pronto para a composição do módulo.</returns>
    public static ProposalGateRegistry CreateDefault()
    {
        var gate = new NonEmptyJsonProposalGate();
        var gates = Enum.GetValues<AgentKind>().ToDictionary(kind => kind, _ => (IProposalGate)gate);
        return new ProposalGateRegistry(gates);
    }

    /// <inheritdoc />
    public Result<IProposalGate> Resolve(AgentKind kind)
    {
        if (_gates.TryGetValue(kind, out var gate))
        {
            return Result<IProposalGate>.Success(gate);
        }

        return Result<IProposalGate>.Failure(AgentsErrors.ProposalInvalid);
    }
}
