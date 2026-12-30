using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Strategy;

/// <summary>
/// Rascunho JSON devolvido pelo estrategista, com tokens liquidados. Sem prompt.
/// </summary>
/// <param name="PayloadJson">JSON no contrato <c>agents.strategy.v1</c>.</param>
/// <param name="LanguageTokens">Tokens reportados pelo provedor.</param>
public sealed record DigitalStrategistDraft(string PayloadJson, int LanguageTokens);

/// <summary>
/// Porta do estrategista digital. Devolve JSON no contrato. A correção após falha de gate cabe ao executor.
/// </summary>
public interface IDigitalStrategistAgent
{
    /// <summary>
    /// Gera o documento a partir do pacote. <paramref name="correctionHint"/> traz o erro da primeira recusa.
    /// </summary>
    /// <param name="package">Pacote de entrada, sem HTML e sem segredo.</param>
    /// <param name="correctionHint">Erro do gate na primeira tentativa, ou nulo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O JSON e os tokens, ou falha estável/transitória.</returns>
    Task<Result<DigitalStrategistDraft>> GenerateAsync(
        StrategyInputPackage package,
        string? correctionHint,
        CancellationToken cancellationToken = default);
}
