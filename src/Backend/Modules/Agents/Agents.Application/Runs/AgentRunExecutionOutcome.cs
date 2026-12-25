using Agents.Domain.Usage;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Runs;

/// <summary>
/// Resultado da porta do agente: JSON candidato, se o provedor foi chamado e o uso reportado.
/// </summary>
public sealed class AgentRunExecutionOutcome
{
    private AgentRunExecutionOutcome(
        Result<string> payload,
        bool providerCalled,
        AgentUsageReport usage)
    {
        Payload = payload;
        ProviderCalled = providerCalled;
        Usage = usage;
    }

    /// <summary>
    /// JSON candidato ou falha de negócio/transitória.
    /// </summary>
    public Result<string> Payload { get; }

    /// <summary>
    /// Indica se o adaptador chegou a chamar o provedor externo.
    /// </summary>
    public bool ProviderCalled { get; }

    /// <summary>
    /// Uso reportado. Sem prompt.
    /// </summary>
    public AgentUsageReport Usage { get; }

    /// <summary>
    /// Sucesso com JSON e uso.
    /// </summary>
    /// <param name="payloadJson">JSON candidato.</param>
    /// <param name="providerCalled">Se o provedor foi chamado.</param>
    /// <param name="usage">Uso reportado.</param>
    /// <returns>Resultado de sucesso.</returns>
    public static AgentRunExecutionOutcome Success(string payloadJson, bool providerCalled, AgentUsageReport usage) =>
        new(Result<string>.Success(payloadJson), providerCalled, usage);

    /// <summary>
    /// Falha permanente ou transitória.
    /// </summary>
    /// <param name="error">Erro estável.</param>
    /// <param name="providerCalled">Se o provedor chegou a ser chamado.</param>
    /// <param name="usage">Uso já medido, ou zero.</param>
    /// <returns>Resultado de falha.</returns>
    public static AgentRunExecutionOutcome Failure(Error error, bool providerCalled, AgentUsageReport usage) =>
        new(Result<string>.Failure(error), providerCalled, usage);
}
