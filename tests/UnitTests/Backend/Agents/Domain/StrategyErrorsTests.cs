using Agents.Domain;
using FluentAssertions;

namespace UnitTests.Backend.Agents.Domain;

/// <summary>
/// Catálogo estável dos erros do estrategista digital (roadmap 01, Fase 5).
/// </summary>
public sealed class StrategyErrorsTests
{
    /// <summary>
    /// Os quatro códigos Strategy.* existem com o texto estável do catálogo.
    /// </summary>
    [Fact]
    public void Catalog_ShouldExposeStableStrategyCodes()
    {
        StrategyErrors.BudgetMismatch.Code.Should().Be("Strategy.BudgetMismatch");
        StrategyErrors.ChannelNotInDossier.Code.Should().Be("Strategy.ChannelNotInDossier");
        StrategyErrors.MissingOffer.Code.Should().Be("Strategy.MissingOffer");
        StrategyErrors.ForbiddenClaim.Code.Should().Be("Strategy.ForbiddenClaim");
        StrategyErrors.ProviderUnavailable.Code.Should().Be("Strategy.ProviderUnavailable");
        StrategyErrors.ProviderTransient.Code.Should().Be("Strategy.ProviderTransient");
        StrategyErrors.ProviderTransient.Should().BeAssignableTo<BuildingBlocks.Domain.Primitives.ITransientIntegrationFailure>();
    }
}
