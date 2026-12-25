using Agents.Application.Messaging;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Messaging;
using FluentAssertions;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes do writer de outbox <c>agents.run.requested.v1</c> (Subfase 3.2.1).
/// </summary>
public sealed class AgentRunRequestedOutboxFactoryTests
{
    private static readonly DateTime FixedUtc = new(2026, 12, 18, 21, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Create produz envelope operacional com eventId, correlationId, occurredOnUtc, tenantId e runId, sem segredo.
    /// </summary>
    [Fact]
    public void Create_ComCorridaValida_DeveProduzirEnvelopeSemSegredo()
    {
        var tenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var correlationId = Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6");
        var run = AgentRun.Queue(Guid.NewGuid(), AgentKind.Seo, "factory-key", correlationId).Value;

        var result = AgentRunRequestedOutboxFactory.Create(tenantId, run, FixedUtc);

        result.IsSuccess.Should().BeTrue();
        result.Value.MessageType.Should().Be(AgentsIntegrationMessageTypes.RunRequested);
        result.Value.TenantId.Should().Be(tenantId);
        result.Value.Status.Should().Be(IntegrationOutboxMessageStatus.Pending);
        result.Value.EventId.Should().NotBe(Guid.Empty);

        var envelope = IntegrationEventEnvelopeSerializer.Deserialize(result.Value.PayloadJson);
        envelope.IsSuccess.Should().BeTrue(envelope.IsFailure ? envelope.Error.Description : string.Empty);
        envelope.Value.EventId.Should().Be(result.Value.EventId);
        envelope.Value.MessageType.Should().Be("agents.run.requested.v1");
        envelope.Value.CorrelationId.Should().Be(correlationId);
        envelope.Value.OccurredOnUtc.Should().Be(new DateTimeOffset(FixedUtc, TimeSpan.Zero));
        envelope.Value.TenantId.Should().Be(tenantId);
        envelope.Value.Scope.Should().Be(IntegrationEventScope.Operational);
        envelope.Value.Payload.TryGetProperty("tenantId", out var tenantProperty).Should().BeTrue();
        tenantProperty.GetGuid().Should().Be(tenantId);
        envelope.Value.Payload.TryGetProperty("runId", out var runProperty).Should().BeTrue();
        runProperty.GetGuid().Should().Be(run.Id);
        envelope.Value.Payload.EnumerateObject().Select(property => property.Name)
            .Should().BeEquivalentTo(["tenantId", "runId"]);

        var json = result.Value.PayloadJson;
        json.Contains("token", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        json.Contains("connectionString", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        json.Contains("password", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        json.Contains("apiKey", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        json.Contains("prompt", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        json.Should().NotContain("factory-key");
    }

    /// <summary>
    /// Tenant vazio falha sem montar a linha de outbox.
    /// </summary>
    [Fact]
    public void Create_QuandoTenantVazio_DeveFalhar()
    {
        var run = AgentRun.Queue(Guid.NewGuid(), AgentKind.Geo, "empty-tenant", Guid.NewGuid()).Value;

        var result = AgentRunRequestedOutboxFactory.Create(Guid.Empty, run, FixedUtc);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(MessagingErrors.PayloadInvalid.Code);
    }

    /// <summary>
    /// Instante que não é UTC falha sem montar a linha de outbox.
    /// </summary>
    [Fact]
    public void Create_QuandoInstanteNaoUtc_DeveFalhar()
    {
        var run = AgentRun.Queue(Guid.NewGuid(), AgentKind.Strategist, "local-instant", Guid.NewGuid()).Value;
        var local = new DateTime(2026, 12, 18, 21, 0, 0, DateTimeKind.Local);

        var result = AgentRunRequestedOutboxFactory.Create(Guid.NewGuid(), run, local);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(IntegrationOutboxErrors.InstantNotUtc.Code);
    }
}
