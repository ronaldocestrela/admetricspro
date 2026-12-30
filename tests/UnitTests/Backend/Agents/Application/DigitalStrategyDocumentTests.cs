using Agents.Domain;
using Agents.Domain.Strategy;
using FluentAssertions;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes da fábrica <see cref="DigitalStrategyDocument.Create"/> (roadmap 01, subfase 5.2).
/// </summary>
public sealed class DigitalStrategyDocumentTests
{
    /// <summary>
    /// Documento completo e válido é aceito e conserva o schema.
    /// </summary>
    [Fact]
    public void Create_WhenDocumentIsValid_ShouldSucceed()
    {
        var result = DigitalStrategyDocument.Create(ValidJson());

        result.IsSuccess.Should().BeTrue();
        result.Value.SchemaName.Should().Be(DigitalStrategyDocument.Schema);
        result.Value.Offer.Should().Be("Consultoria de tráfego pago");
        result.Value.ChannelMix.Should().HaveCount(2);
        result.Value.Plan.D30.Should().NotBeEmpty();
        result.Value.Gaps.Should().Contain("brandVoice");
    }

    /// <summary>
    /// JSON inválido ou seção faltando falha sem lançar.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{\"schema\":\"agents.strategy.v1\"}")]
    public void Create_WhenPayloadInvalid_ShouldFail(string payload)
    {
        var result = DigitalStrategyDocument.Create(payload);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalInvalid.Code);
    }

    /// <summary>
    /// Documento sem oferta devolve Strategy.MissingOffer.
    /// </summary>
    [Fact]
    public void Create_WhenOfferMissing_ShouldReturnMissingOffer()
    {
        var json = ValidJson().Replace("\"offer\": \"Consultoria de tráfego pago\"", "\"offer\": \"\"");

        var result = DigitalStrategyDocument.Create(json);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(StrategyErrors.MissingOffer.Code);
    }

    /// <summary>
    /// Meta de CPA menor que zero é inválida.
    /// </summary>
    [Fact]
    public void Create_WhenCpaTargetNegative_ShouldFail()
    {
        var json = ValidJson().Replace("\"target\": 80", "\"target\": -1");

        var result = DigitalStrategyDocument.Create(json);

        result.IsFailure.Should().BeTrue();
    }

    internal static string ValidJson() =>
        """
        {
          "schema": "agents.strategy.v1",
          "positioning": "Consultoria próxima para agências que precisam de previsibilidade.",
          "offer": "Consultoria de tráfego pago",
          "icp": "Agências de médio porte no Brasil",
          "market": { "country": "Brasil", "city": "São Paulo" },
          "funnel": {
            "attract": { "action": "Publicar prova orgânica semanal" },
            "capture": { "action": "Oferecer diagnóstico na página" },
            "convert": { "action": "Agendar conversa comercial" }
          },
          "channelMix": [
            { "channel": "OrganicInstagram", "role": "Organic", "connected": true, "active": true },
            { "channel": "MetaAds", "role": "Paid", "connected": true, "active": true, "paidSharePercent": 100 }
          ],
          "paidReserve": null,
          "messages": {
            "attract": "Mostre o método com prova e recorte de praça.",
            "capture": "Convide para o diagnóstico.",
            "convert": "Feche a conversa com o próximo passo."
          },
          "kpis": [
            { "name": "Leads", "baseline": null, "target": 40 },
            { "name": "CPA", "baseline": null, "target": 80 }
          ],
          "plan": {
            "d30": [ { "action": "Alinhar oferta e página", "owner": "Agency" } ],
            "d60": [ { "action": "Ligar a conta Meta", "owner": "Client" } ],
            "d90": [ { "action": "Revisar mix e hipóteses", "owner": "Agency" } ]
          },
          "hypotheses": [
            { "statement": "Criativo de prova reduz CPA", "channel": "MetaAds", "stopCriterion": "CPA acima de 120 por 7 dias" }
          ],
          "gaps": [ "brandVoice" ],
          "input": {
            "dossierId": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910",
            "dossierVersion": 1,
            "monthlyMediaBudget": 5000,
            "channels": [ "OrganicInstagram", "MetaAds" ],
            "offer": "Consultoria de tráfego pago",
            "icp": "Agências de médio porte no Brasil",
            "market": { "country": "Brasil", "city": "São Paulo" },
            "seoReportId": null,
            "geoReportId": null,
            "paidMetricsPresent": false,
            "socialMetricsPresent": false,
            "connectedChannels": [ "OrganicInstagram" ]
          },
          "forbiddenTermsSnapshot": [ "garantido", "milagre" ]
        }
        """;
}
