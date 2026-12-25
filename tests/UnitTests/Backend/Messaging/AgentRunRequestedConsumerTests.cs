using Agents.Application.Abstractions;
using global::Agents.Domain;
using global::Agents.Domain.Runs;
using Agents.Application.Messaging;
using Agents.Application.Runs.Commands.ExecuteAgentRun;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Messaging.Persistence;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Messaging;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Infrastructure.MultiTenancy;
using BuildingBlocks.Messaging.Consumers;
using BuildingBlocks.Messaging.Contracts;
using FluentAssertions;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using WebApi.Configuration;
using WebApi.Messaging;
using Xunit;

namespace UnitTests.Backend.Messaging;

/// <summary>
/// Consumidor de <c>agents.run.requested.v1</c>: tenant, inbox e política de ack.
/// </summary>
public sealed class AgentRunRequestedConsumerTests
{
    /// <summary>
    /// Envelope operacional sem tenantId vai para dead-letter e não abre persistência de Agents.
    /// </summary>
    [Fact]
    public async Task Consume_WhenOperationalEnvelopeHasNoTenant_RejectsWithoutOpeningAgentsPersistence()
    {
        var eventId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        var json =
            $$"""
            {
              "eventId": "{{eventId}}",
              "messageType": "{{AgentsIntegrationMessageTypes.RunRequested}}",
              "correlationId": "{{Guid.NewGuid()}}",
              "occurredOnUtc": "2026-12-18T21:00:00+00:00",
              "scope": "operational",
              "payload": { "runId": "{{runId}}" }
            }
            """;
        var transport = new IntegrationEventTransportMessage
        {
            MessageType = AgentsIntegrationMessageTypes.RunRequested,
            Json = json,
            EventId = eventId,
            TenantId = null,
        };

        var runs = Substitute.For<IAgentRunRepository>();
        var sender = Substitute.For<ICommandBus>();
        var inbox = Substitute.For<IIntegrationInboxStore>();
        var consumer = BuildConsumer(inbox, sender, runs, Substitute.For<IIntegrationOutboxStore>(), out _);

        var act = () => consumer.Consume(CreateContext(transport));

        var thrown = await act.Should().ThrowAsync<IntegrationMessageRejectedException>();
        thrown.Which.ErrorCode.Should().Be(MessagingErrors.TenantRequired.Code);
        await sender.DidNotReceive().SendAsync(Arg.Any<ExecuteAgentRunCommand>(), Arg.Any<CancellationToken>());
        await runs.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await inbox.DidNotReceive().ExistsAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Primeira entrega restaura o tenant, despacha ExecuteAgentRunCommand e grava inbox.
    /// </summary>
    [Fact]
    public async Task Consume_WhenNewMessage_RestoresTenantDispatchesAndRecordsInbox()
    {
        var tenantId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        var eventId = Guid.NewGuid();
        var transport = CreateTransport(tenantId, runId, eventId);

        var inbox = Substitute.For<IIntegrationInboxStore>();
        inbox.ExistsAsync(eventId, AgentRunRequestedConsumer.ConsumerName, Arg.Any<CancellationToken>()).Returns(false);
        inbox.TryRecordAsync(eventId, AgentRunRequestedConsumer.ConsumerName, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var sender = Substitute.For<ICommandBus>();
        sender.SendAsync(Arg.Any<ExecuteAgentRunCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        var consumer = BuildConsumer(inbox, sender, Substitute.For<IAgentRunRepository>(), Substitute.For<IIntegrationOutboxStore>(), out var tenants);
        await consumer.Consume(CreateContext(transport));

        tenants.TenantContext.Should().NotBeNull();
        tenants.TenantContext!.TenantId.Should().Be(tenantId);
        await sender.Received(1).SendAsync(
            Arg.Is<ExecuteAgentRunCommand>(command => command.RunId == runId),
            Arg.Any<CancellationToken>());
        await inbox.Received(1).TryRecordAsync(
            eventId,
            AgentRunRequestedConsumer.ConsumerName,
            Arg.Any<DateTime>(),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Reentrega com inbox existente não chama MediatR.
    /// </summary>
    [Fact]
    public async Task Consume_WhenAlreadyInInbox_DoesNotDispatchCommand()
    {
        var tenantId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        var eventId = Guid.NewGuid();
        var transport = CreateTransport(tenantId, runId, eventId);

        var inbox = Substitute.For<IIntegrationInboxStore>();
        inbox.ExistsAsync(eventId, AgentRunRequestedConsumer.ConsumerName, Arg.Any<CancellationToken>()).Returns(true);

        var sender = Substitute.For<ICommandBus>();
        var consumer = BuildConsumer(inbox, sender, Substitute.For<IAgentRunRepository>(), Substitute.For<IIntegrationOutboxStore>(), out _);
        await consumer.Consume(CreateContext(transport));

        await sender.DidNotReceive().SendAsync(Arg.Any<ExecuteAgentRunCommand>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Agents.RunNotFound dá ack e grava inbox.
    /// </summary>
    [Fact]
    public async Task Consume_WhenRunNotFound_AcknowledgesAndRecordsInbox()
    {
        var tenantId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        var eventId = Guid.NewGuid();
        var transport = CreateTransport(tenantId, runId, eventId);

        var inbox = Substitute.For<IIntegrationInboxStore>();
        inbox.ExistsAsync(eventId, AgentRunRequestedConsumer.ConsumerName, Arg.Any<CancellationToken>()).Returns(false);
        inbox.TryRecordAsync(eventId, AgentRunRequestedConsumer.ConsumerName, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var sender = Substitute.For<ICommandBus>();
        sender.SendAsync(Arg.Any<ExecuteAgentRunCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Failure(AgentsErrors.RunNotFound)));

        var consumer = BuildConsumer(inbox, sender, Substitute.For<IAgentRunRepository>(), Substitute.For<IIntegrationOutboxStore>(), out _);
        await consumer.Consume(CreateContext(transport));

        await inbox.Received(1).TryRecordAsync(
            eventId,
            AgentRunRequestedConsumer.ConsumerName,
            Arg.Any<DateTime>(),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Falha transitória reagenda a mesma linha de outbox e não grava inbox.
    /// </summary>
    [Fact]
    public async Task Consume_WhenTransientFailure_ReschedulesOutboxWithoutInbox()
    {
        var tenantId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        var eventId = Guid.NewGuid();
        var transport = CreateTransport(tenantId, runId, eventId);

        var inbox = Substitute.For<IIntegrationInboxStore>();
        inbox.ExistsAsync(eventId, AgentRunRequestedConsumer.ConsumerName, Arg.Any<CancellationToken>()).Returns(false);

        var sender = Substitute.For<ICommandBus>();
        sender.SendAsync(Arg.Any<ExecuteAgentRunCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Failure(new TransientRunFailure())));

        var published = IntegrationOutboxMessage.Create(
            Guid.NewGuid(),
            eventId,
            AgentsIntegrationMessageTypes.RunRequested,
            transport.Json,
            tenantId,
            DateTime.UtcNow).Value;
        published.MarkInProgress(DateTime.UtcNow);
        published.MarkPublished();

        var outboxStore = Substitute.For<IIntegrationOutboxStore>();
        outboxStore.GetByEventIdAsync(eventId, Arg.Any<CancellationToken>()).Returns(published);
        outboxStore.UpdateAsync(Arg.Any<IntegrationOutboxMessage>(), Arg.Any<CancellationToken>()).Returns(Result.Success());

        var consumer = BuildConsumer(inbox, sender, Substitute.For<IAgentRunRepository>(), outboxStore, out _);
        await consumer.Consume(CreateContext(transport));

        await inbox.DidNotReceive().TryRecordAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
        await outboxStore.Received(1).UpdateAsync(
            Arg.Is<IntegrationOutboxMessage>(message => message.Status == IntegrationOutboxMessageStatus.Pending),
            Arg.Any<CancellationToken>());
    }

    private static IntegrationEventTransportMessage CreateTransport(Guid tenantId, Guid runId, Guid eventId)
    {
        var run = AgentRun.Queue(Guid.NewGuid(), AgentKind.Seo, "consumer-key", Guid.NewGuid()).Value;
        var outbox = AgentRunRequestedOutboxFactory.Create(tenantId, run, DateTime.UtcNow).Value;
        var envelope = IntegrationEventEnvelopeSerializer.Deserialize(outbox.PayloadJson).Value;
        using var payload = System.Text.Json.JsonDocument.Parse(
            $$"""{"tenantId":"{{tenantId}}","runId":"{{runId}}"}""");
        var rebuilt = IntegrationEventEnvelope.Create(
            eventId,
            AgentsIntegrationMessageTypes.RunRequested,
            envelope.CorrelationId,
            envelope.OccurredOnUtc,
            IntegrationEventScope.Operational,
            tenantId,
            payload.RootElement.Clone()).Value;

        return new IntegrationEventTransportMessage
        {
            MessageType = AgentsIntegrationMessageTypes.RunRequested,
            Json = IntegrationEventEnvelopeSerializer.Serialize(rebuilt),
            EventId = eventId,
            TenantId = tenantId,
        };
    }

    private static AgentRunRequestedConsumer BuildConsumer(
        IIntegrationInboxStore inbox,
        ICommandBus sender,
        IAgentRunRepository runs,
        IIntegrationOutboxStore outbox,
        out ITenantContextAccessor tenants)
    {
        tenants = new TenantContextAccessor();
        var services = new ServiceCollection();
        services.AddSingleton(inbox);
        services.AddSingleton(sender);
        services.AddSingleton(runs);
        services.AddSingleton(outbox);
        services.AddSingleton(tenants);
        services.AddSingleton<IOptions<AgentRunConsumerOptions>>(Options.Create(new AgentRunConsumerOptions()));
        var provider = services.BuildServiceProvider();
        return new AgentRunRequestedConsumer(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new AgentRunConsumerOptions()));
    }

    private static ConsumeContext<IntegrationEventTransportMessage> CreateContext(IntegrationEventTransportMessage message)
    {
        var context = Substitute.For<ConsumeContext<IntegrationEventTransportMessage>>();
        context.Message.Returns(message);
        context.CancellationToken.Returns(CancellationToken.None);
        return context;
    }

    private sealed record TransientRunFailure()
        : Error("Agents.Transient", "Falha transitória de teste.", ErrorType.Failure), ITransientIntegrationFailure
    {
        /// <inheritdoc />
        public DateTimeOffset? NextAttemptAtUtc => DateTimeOffset.UtcNow.AddMinutes(1);
    }
}
