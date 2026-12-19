using System.Text.Json;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Messaging;

/// <summary>
/// Monta o envelope <c>agents.run.requested.v1</c> com <c>tenantId</c> e <c>runId</c>, sem segredo.
/// </summary>
public static class AgentRunRequestedOutboxFactory
{
    /// <summary>
    /// Cria a linha de outbox operacional da corrida enfileirada.
    /// </summary>
    /// <param name="tenantId">Tenant resolvido no escopo.</param>
    /// <param name="run">Execução já criada, ainda não commitada.</param>
    /// <param name="occurredAtUtc">Instante UTC da gravação.</param>
    /// <returns>Linha de outbox ou falha de envelope.</returns>
    public static Result<IntegrationOutboxMessage> Create(Guid tenantId, AgentRun run, DateTime occurredAtUtc)
    {
        ArgumentNullException.ThrowIfNull(run);

        if (tenantId == Guid.Empty || run.Id == Guid.Empty || run.CorrelationId == Guid.Empty)
        {
            return Result<IntegrationOutboxMessage>.Failure(MessagingErrors.PayloadInvalid);
        }

        if (occurredAtUtc.Kind != DateTimeKind.Utc)
        {
            return Result<IntegrationOutboxMessage>.Failure(IntegrationOutboxErrors.InstantNotUtc);
        }

        using var payloadDoc = JsonDocument.Parse(
            $$"""
            {
              "tenantId":"{{tenantId}}",
              "runId":"{{run.Id}}"
            }
            """);

        var envelopeResult = IntegrationEventEnvelope.Create(
            Guid.NewGuid(),
            AgentsIntegrationMessageTypes.RunRequested,
            run.CorrelationId,
            new DateTimeOffset(occurredAtUtc, TimeSpan.Zero),
            IntegrationEventScope.Operational,
            tenantId,
            payloadDoc.RootElement.Clone());

        if (envelopeResult.IsFailure)
        {
            return Result<IntegrationOutboxMessage>.Failure(envelopeResult.Error);
        }

        var json = IntegrationEventEnvelopeSerializer.Serialize(envelopeResult.Value);
        return IntegrationOutboxMessage.Create(
            Guid.NewGuid(),
            envelopeResult.Value.EventId,
            AgentsIntegrationMessageTypes.RunRequested,
            json,
            tenantId,
            occurredAtUtc);
    }
}
