using Agents.Application.Abstractions;
using Agents.Application.Proposals;
using Agents.Domain;
using Agents.Domain.Runs;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes do registro de gates por <see cref="AgentKind"/> (Subfase 4.1).
/// </summary>
public sealed class ProposalGateRegistryTests
{
    /// <summary>
    /// Kind sem gate registrado devolve Agents.ProposalInvalid.
    /// </summary>
    [Fact]
    public void Resolve_QuandoKindSemGate_DeveRetornarProposalInvalid()
    {
        var registry = new ProposalGateRegistry(new Dictionary<AgentKind, IProposalGate>());

        var result = registry.Resolve(AgentKind.Seo);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalInvalid.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Kind com gate devolve a instância registrada.
    /// </summary>
    [Fact]
    public void Resolve_QuandoKindRegistrado_DeveRetornarOGate()
    {
        var gate = new NonEmptyJsonProposalGate();
        var registry = new ProposalGateRegistry(new Dictionary<AgentKind, IProposalGate>
        {
            [AgentKind.Strategist] = gate,
        });

        var result = registry.Resolve(AgentKind.Strategist);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(gate);
    }

    /// <summary>
    /// O registro da plataforma cobre os dez kinds com o gate genérico.
    /// </summary>
    [Fact]
    public void CreateDefault_DeveRegistrarGateGenericoParaTodosOsKinds()
    {
        var registry = ProposalGateRegistry.CreateDefault();

        foreach (var kind in Enum.GetValues<AgentKind>())
        {
            var resolved = registry.Resolve(kind);
            resolved.IsSuccess.Should().BeTrue($"o kind {kind} precisa de gate nesta fase");
            resolved.Value.Should().BeOfType<NonEmptyJsonProposalGate>();
        }
    }
}
