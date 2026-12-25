using Agents.Domain;
using Agents.Domain.Usage;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using Xunit;

namespace UnitTests.Backend.Agents.Domain;

/// <summary>
/// Testes do ledger mensal de uso dos agentes (Subfase 6.1).
/// </summary>
public sealed class AgentUsageLedgerTests
{
    private static readonly AgentUsageCeilings Generous = new(100_000, 100, 1_000, 50);

    /// <summary>
    /// Reserva e consumo do mesmo mês civil UTC entram na conta da classe.
    /// </summary>
    [Fact]
    public void Reserve_QuandoCabeNoTeto_DeveSomarHeldEConsumedDoMes()
    {
        var ledger = AgentUsageLedger.Open(2026, 12);
        ledger.SeedConsumed(AgentUsageClass.LanguageTokens, 1_000).IsSuccess.Should().BeTrue();

        var reserved = ledger.Reserve(Guid.NewGuid(), AgentUsageClass.LanguageTokens, 8_000, Generous);

        reserved.IsSuccess.Should().BeTrue();
        ledger.Used(AgentUsageClass.LanguageTokens).Should().Be(9_000);
        ledger.Held(AgentUsageClass.LanguageTokens).Should().Be(8_000);
        ledger.Consumed(AgentUsageClass.LanguageTokens).Should().Be(1_000);
    }

    /// <summary>
    /// Estourar o teto devolve Agents.QuotaExceeded e não altera o mês.
    /// </summary>
    [Fact]
    public void Reserve_QuandoEstouraTeto_DeveRetornarQuotaExceeded()
    {
        var ledger = AgentUsageLedger.Open(2026, 12);
        ledger.SeedConsumed(AgentUsageClass.SiteCrawl, 5).IsSuccess.Should().BeTrue();
        var ceilings = new AgentUsageCeilings(100_000, 100, 1_000, 5);

        var reserved = ledger.Reserve(Guid.NewGuid(), AgentUsageClass.SiteCrawl, 1, ceilings);

        reserved.IsFailure.Should().BeTrue();
        reserved.Error.Code.Should().Be(AgentsErrors.QuotaExceeded.Code);
        reserved.Error.Type.Should().Be(ErrorType.Conflict);
        ledger.Used(AgentUsageClass.SiteCrawl).Should().Be(5);
        ledger.Reservations.Should().BeEmpty();
    }

    /// <summary>
    /// Classes diferentes não compartilham o mesmo teto.
    /// </summary>
    [Fact]
    public void Reserve_QuandoOutraClasseEstoura_NaoDeveBloquearClasseLivre()
    {
        var ledger = AgentUsageLedger.Open(2026, 12);
        var ceilings = new AgentUsageCeilings(100_000, 0, 1_000, 50);

        ledger.Reserve(Guid.NewGuid(), AgentUsageClass.Image, 1, ceilings).Error.Code
            .Should().Be(AgentsErrors.QuotaExceeded.Code);

        var tokens = ledger.Reserve(Guid.NewGuid(), AgentUsageClass.LanguageTokens, 10, ceilings);
        tokens.IsSuccess.Should().BeTrue();
    }

    /// <summary>
    /// Virada de mês UTC não mistura períodos.
    /// </summary>
    [Fact]
    public void Period_QuandoViraOMesUtc_NaoDeveMisturarConsumo()
    {
        var december = AgentUsagePeriod.FromUtc(new DateTime(2026, 12, 31, 23, 59, 0, DateTimeKind.Utc));
        var january = AgentUsagePeriod.FromUtc(new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        december.Year.Should().Be(2026);
        december.Month.Should().Be(12);
        january.Year.Should().Be(2027);
        january.Month.Should().Be(1);
        december.Should().NotBe(january);
    }

    /// <summary>
    /// Liquidação com uso menor que a reserva libera a diferença.
    /// </summary>
    [Fact]
    public void Settle_QuandoUsoMenorQueReserva_DeveLiberarADiferenca()
    {
        var ledger = AgentUsageLedger.Open(2026, 12);
        var runId = Guid.NewGuid();
        ledger.Reserve(runId, AgentUsageClass.VideoSeconds, 15, Generous).IsSuccess.Should().BeTrue();

        var settled = ledger.Settle(runId, AgentUsageClass.VideoSeconds, 8);

        settled.IsSuccess.Should().BeTrue();
        ledger.Held(AgentUsageClass.VideoSeconds).Should().Be(0);
        ledger.Consumed(AgentUsageClass.VideoSeconds).Should().Be(8);
        ledger.Used(AgentUsageClass.VideoSeconds).Should().Be(8);
        ledger.Reservations.Should().ContainSingle(item => item.Status == AgentUsageReservationStatus.Settled);
    }

    /// <summary>
    /// Release zera a reserva held sem gravar consumo.
    /// </summary>
    [Fact]
    public void Release_QuandoHeld_DeveZerarReservaSemConsumo()
    {
        var ledger = AgentUsageLedger.Open(2026, 12);
        var runId = Guid.NewGuid();
        ledger.Reserve(runId, AgentUsageClass.Image, 1, Generous).IsSuccess.Should().BeTrue();

        var released = ledger.Release(runId, AgentUsageClass.Image);

        released.IsSuccess.Should().BeTrue();
        ledger.Held(AgentUsageClass.Image).Should().Be(0);
        ledger.Consumed(AgentUsageClass.Image).Should().Be(0);
        ledger.Reservations.Should().ContainSingle(item => item.Status == AgentUsageReservationStatus.Released);
    }

    /// <summary>
    /// O ledger não expõe prompt nem texto de modelo.
    /// </summary>
    [Fact]
    public void Ledger_NaoDeveExporPromptNemTextoDeModelo()
    {
        var names = typeof(AgentUsageLedger).GetProperties().Select(property => property.Name)
            .Concat(typeof(AgentUsageReservation).GetProperties().Select(property => property.Name))
            .Concat(typeof(AgentUsageMonth).GetProperties().Select(property => property.Name));

        names.Should().NotContain(name =>
            name.Contains("Prompt", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Payload", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Model", StringComparison.OrdinalIgnoreCase));
    }
}
