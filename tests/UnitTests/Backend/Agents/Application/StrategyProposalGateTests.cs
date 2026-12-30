using Agents.Application.Strategy;
using Agents.Domain;
using FluentAssertions;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes do gate da proposta Strategist (roadmap 01, subfase 5.2).
/// </summary>
public sealed class StrategyProposalGateTests
{
    private readonly StrategyProposalGate _gate = new();

    /// <summary>
    /// Documento válido com mix, plano 30/60/90 e hipóteses passa no gate.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_WhenDocumentIsValid_ShouldAccept()
    {
        var result = await _gate.EvaluateAsync(DigitalStrategyDocumentTests.ValidJson(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PayloadJson.Should().Contain("agents.strategy.v1");
    }

    /// <summary>
    /// Soma paga diferente do combinado devolve Strategy.BudgetMismatch.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_WhenPaidShareDoesNotClose_ShouldReturnBudgetMismatch()
    {
        var json = DigitalStrategyDocumentTests.ValidJson()
            .Replace("\"paidSharePercent\": 100", "\"paidSharePercent\": 80");

        var result = await _gate.EvaluateAsync(json, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(StrategyErrors.BudgetMismatch.Code);
    }

    /// <summary>
    /// Reserva explícita permite soma menor que 100.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_WhenReserveExplainsRemainder_ShouldAccept()
    {
        var json = DigitalStrategyDocumentTests.ValidJson()
            .Replace("\"paidSharePercent\": 100", "\"paidSharePercent\": 80")
            .Replace("\"paidReserve\": null", "\"paidReserve\": { \"name\": \"Testes\", \"percent\": 20 }");

        var result = await _gate.EvaluateAsync(json, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    /// <summary>
    /// Canal extra devolve Strategy.ChannelNotInDossier.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_WhenChannelNotInDossier_ShouldFail()
    {
        var json = DigitalStrategyDocumentTests.ValidJson()
            .Replace(
                "{ \"channel\": \"MetaAds\", \"role\": \"Paid\", \"connected\": true, \"active\": true, \"paidSharePercent\": 100 }",
                "{ \"channel\": \"MetaAds\", \"role\": \"Paid\", \"connected\": true, \"active\": true, \"paidSharePercent\": 50 }, { \"channel\": \"GoogleAds\", \"role\": \"Paid\", \"connected\": false, \"active\": false, \"paidSharePercent\": 50 }");

        var result = await _gate.EvaluateAsync(json, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(StrategyErrors.ChannelNotInDossier.Code);
    }

    /// <summary>
    /// Termo proibido no texto devolve Strategy.ForbiddenClaim.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_WhenForbiddenTermPresent_ShouldFail()
    {
        var json = DigitalStrategyDocumentTests.ValidJson()
            .Replace("Mostre o método com prova e recorte de praça.", "Resultado garantido em 7 dias.");

        var result = await _gate.EvaluateAsync(json, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(StrategyErrors.ForbiddenClaim.Code);
    }

    /// <summary>
    /// Canal não conectado prometido como ativo falha.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_WhenDisconnectedChannelPromisedActive_ShouldFail()
    {
        var json = DigitalStrategyDocumentTests.ValidJson()
            .Replace(
                "{ \"channel\": \"MetaAds\", \"role\": \"Paid\", \"connected\": true, \"active\": true, \"paidSharePercent\": 100 }",
                "{ \"channel\": \"MetaAds\", \"role\": \"Paid\", \"connected\": false, \"active\": true, \"paidSharePercent\": 100 }");

        var result = await _gate.EvaluateAsync(json, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
    }

    /// <summary>
    /// Baseline preenchido sem métrica no pacote é recusado.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_WhenBaselineWithoutMetric_ShouldFail()
    {
        var json = DigitalStrategyDocumentTests.ValidJson()
            .Replace("{ \"name\": \"Leads\", \"baseline\": null, \"target\": 40 }", "{ \"name\": \"Leads\", \"baseline\": 12, \"target\": 40 }");

        var result = await _gate.EvaluateAsync(json, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
    }

    /// <summary>
    /// Documento sem oferta devolve Strategy.MissingOffer.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_WhenOfferMissing_ShouldReturnMissingOffer()
    {
        var json = DigitalStrategyDocumentTests.ValidJson()
            .Replace("\"offer\": \"Consultoria de tráfego pago\"", "\"offer\": \"\"");

        var result = await _gate.EvaluateAsync(json, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(StrategyErrors.MissingOffer.Code);
    }
}
