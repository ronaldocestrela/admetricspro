using Agents.Application.Messaging;
using Agents.Application.Runs.Commands.ExecuteAgentRun;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Messaging.Persistence;
using BuildingBlocks.Domain.Messaging;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Messaging.Consumers;
using BuildingBlocks.Messaging.Contracts;
using MassTransit;
using MediatR;
using Microsoft.Extensions.Options;
using WebApi.Configuration;

namespace WebApi.Messaging;

/// <summary>
/// Consumidor de <c>agents.run.requested.v1</c>: restaura o tenant e traduz para <see cref="ExecuteAgentRunCommand"/>.
/// </summary>
public sealed class AgentRunRequestedConsumer(
    IServiceScopeFactory scopeFactory,
    IOptions<AgentRunConsumerOptions> consumerOptions) : IConsumer<IntegrationEventTransportMessage>
{
    /// <summary>
    /// Nome estável da fila e do consumidor para inbox.
    /// </summary>
    public const string ConsumerName = "admetricspro.agents.run-requested";

    /// <inheritdoc />
    public async Task Consume(ConsumeContext<IntegrationEventTransportMessage> context)
    {
        if (!string.Equals(context.Message.MessageType, AgentsIntegrationMessageTypes.RunRequested, StringComparison.Ordinal))
        {
            return;
        }

        using var scope = scopeFactory.CreateScope();
        var services = scope.ServiceProvider;

        var dispatcher = new IntegrationConsumerDispatcher(
            services.GetRequiredService<ISender>(),
            services.GetRequiredService<IIntegrationInboxStore>(),
            services.GetRequiredService<BuildingBlocks.Application.MultiTenancy.ITenantContextAccessor>(),
            ConsumerName);

        var dispatch = await dispatcher.DispatchWithDispositionAsync(
            context.Message,
            CreateCommand,
            context.CancellationToken);

        if (dispatch.Result.IsFailure
            && dispatch.Result.Error.Code is "Messaging.PayloadInvalid" or "Messaging.TenantRequired")
        {
            throw new IntegrationMessageRejectedException(dispatch.Result.Error.Code);
        }

        if (dispatch.Disposition.Action == IntegrationMessageDispositionAction.RetryTransport)
        {
            throw new InvalidOperationException(
                dispatch.Result.IsFailure
                    ? dispatch.Result.Error.Description
                    : "Falha inesperada no consumidor de corrida de agente.");
        }

        if (dispatch.Disposition.Action == IntegrationMessageDispositionAction.Reschedule)
        {
            await ApplyConsumerRescheduleAsync(services, context.Message, dispatch, consumerOptions.Value, context.CancellationToken);
        }
    }

    private static IRequest<Result> CreateCommand(IntegrationEventEnvelope envelope)
    {
        var runId = envelope.Payload.GetProperty("runId").GetGuid();
        return new ExecuteAgentRunCommand(runId);
    }

    private static async Task ApplyConsumerRescheduleAsync(
        IServiceProvider services,
        IntegrationEventTransportMessage transport,
        IntegrationConsumerDispatchResult dispatch,
        AgentRunConsumerOptions options,
        CancellationToken cancellationToken)
    {
        var envelopeResult = IntegrationEventEnvelopeSerializer.Deserialize(transport.Json);
        if (envelopeResult.IsFailure)
        {
            return;
        }

        var eventId = envelopeResult.Value.EventId;
        var outboxStore = services.GetRequiredService<IIntegrationOutboxStore>();
        var line = await outboxStore.GetByEventIdAsync(eventId, cancellationToken);
        if (line is null)
        {
            return;
        }

        var maxAttempts = Math.Max(1, options.MaxAttempts);
        if (line.AttemptCount >= maxAttempts)
        {
            line.MarkDeadLetter(dispatch.Result.Error.Code);
            await outboxStore.UpdateAsync(line, cancellationToken);
            return;
        }

        var nextAttempt = dispatch.Disposition.NextAttemptAtUtc?.UtcDateTime
            ?? DateTime.UtcNow.AddSeconds(Math.Max(1, options.RetryAfterSeconds));
        line.ScheduleForConsumerRetry(nextAttempt, dispatch.Result.Error.Code, DateTime.UtcNow);
        await outboxStore.UpdateAsync(line, cancellationToken);
    }
}
