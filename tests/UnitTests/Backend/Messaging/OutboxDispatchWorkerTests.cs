using Agents.Application.Messaging;
using Agents.Application.Runs.Commands.ExecuteAgentRun;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging.Persistence;
using BuildingBlocks.Application.Messaging.Scheduling;
using BuildingBlocks.Application.Messaging.Transport;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Messaging;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Infrastructure.MultiTenancy;
using BuildingBlocks.Infrastructure.Persistence.Messaging;
using FluentAssertions;
using Master.Application.FeatureFlags.Services;
using Master.Application.Tenants.Queries.GetTenantDetails;
using Master.Application.Tenants.Queries.GetTenants;
using Master.Domain.FeatureFlags;
using Master.Domain.Tenants;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using WebApi.Background;
using WebApi.Configuration;
using Xunit;
using BuildingBlocks.Application.Messaging;

namespace UnitTests.Backend.Messaging;

/// <summary>
/// Testes do <see cref="OutboxDispatchWorker"/>.
/// </summary>
public sealed class OutboxDispatchWorkerTests
{
    /// <summary>
    /// Com <c>Messaging:Enabled=false</c> o worker não executa o laço.
    /// </summary>
    [Fact]
    public async Task RunCycleAsync_MessagingDesligado_NaoConsultaTenants()
    {
        var sender = Substitute.For<ICommandBus>();
        var worker = CreateWorker(
            sender,
            Substitute.For<IFeatureFlagService>(),
            messagingEnabled: false,
            dispatchEnabled: true);

        await worker.RunCycleAsync(CancellationToken.None);
        await sender.DidNotReceive().SendAsync(Arg.Any<GetTenantsQuery>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Kill switch de despacho impede consulta ao catálogo.
    /// </summary>
    [Fact]
    public async Task RunCycleAsync_KillSwitchArmado_NaoConsultaTenants()
    {
        var sender = Substitute.For<ICommandBus>();
        var featureFlags = Substitute.For<IFeatureFlagService>();
        featureFlags
            .IsFeatureEnabledAsync(MasterCatalogFeatureFlagKeys.MessagingDispatch, null, Arg.Any<CancellationToken>())
            .Returns(true);

        var worker = CreateWorker(sender, featureFlags, messagingEnabled: true, dispatchEnabled: true);
        await worker.RunCycleAsync(CancellationToken.None);

        await sender.DidNotReceive().SendAsync(Arg.Any<GetTenantsQuery>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Kill switch de dispatch dos agentes não publica <c>agents.run.requested.v1</c> e executa a corrida no processo.
    /// Outros tipos continuam sendo publicados.
    /// </summary>
    [Fact]
    public async Task RunCycleAsync_AgentsDispatchKilled_NaoPublicaCorridaEExecutaNoProcesso()
    {
        var tenantId = Guid.NewGuid();
        var run = AgentRun.Queue(Guid.NewGuid(), AgentKind.Seo, "dispatch-key", Guid.NewGuid()).Value;
        var agentsLine = AgentRunRequestedOutboxFactory.Create(tenantId, run, DateTime.UtcNow).Value;
        var otherLine = IntegrationOutboxMessage.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "messaging.ping.v1",
            "{}",
            tenantId,
            DateTime.UtcNow).Value;

        var tenantOutbox = new ClaimOnceOutboxStore([agentsLine, otherLine]);
        var masterOutbox = new ClaimOnceOutboxStore([]);
        var publisher = Substitute.For<IIntegrationEventPublisher>();
        publisher.PublishAsync(Arg.Any<IntegrationOutboxMessage>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var sender = Substitute.For<ICommandBus>();
        sender.SendAsync(Arg.Any<GetTenantsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result<IReadOnlyList<TenantDetailsResponse>>.Success(
            [
                new TenantDetailsResponse(
                    tenantId,
                    "Acme",
                    "00000000000000",
                    "acme",
                    nameof(TenantStatus.Active),
                    "Pro",
                    null,
                    DateTime.UtcNow),
            ]));
        sender.SendAsync(Arg.Any<ExecuteAgentRunCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        var featureFlags = Substitute.For<IFeatureFlagService>();
        featureFlags
            .IsFeatureEnabledAsync(MasterCatalogFeatureFlagKeys.MessagingDispatch, null, Arg.Any<CancellationToken>())
            .Returns(false);
        featureFlags
            .IsFeatureEnabledAsync(MasterCatalogFeatureFlagKeys.AgentsDispatch, null, Arg.Any<CancellationToken>())
            .Returns(true);

        var worker = CreateDrainWorker(sender, featureFlags, publisher, masterOutbox, tenantOutbox);
        await worker.RunCycleAsync(CancellationToken.None);

        await publisher.DidNotReceive().PublishAsync(
            Arg.Is<IntegrationOutboxMessage>(line => line.MessageType == AgentsIntegrationMessageTypes.RunRequested),
            Arg.Any<CancellationToken>());
        await publisher.Received(1).PublishAsync(
            Arg.Is<IntegrationOutboxMessage>(line => line.MessageType == "messaging.ping.v1"),
            Arg.Any<CancellationToken>());
        await sender.Received(1).SendAsync(
            Arg.Is<ExecuteAgentRunCommand>(command => command.RunId == run.Id),
            Arg.Any<CancellationToken>());
    }

    private static OutboxDispatchWorker CreateWorker(
        ICommandBus sender,
        IFeatureFlagService featureFlags,
        bool messagingEnabled,
        bool dispatchEnabled)
    {
        var leader = Substitute.For<IMessagingSchedulerLeader>();
        leader.TryLeadCycleAsync(Arg.Any<CancellationToken>()).Returns(Result.Success());

        var services = new ServiceCollection();
        services.AddSingleton(sender);
        services.AddSingleton(featureFlags);
        services.AddScoped<IMessagingSchedulerLeader>(_ => leader);
        services.AddSingleton(Options.Create(new MessagingOptions { Enabled = messagingEnabled }));
        services.AddSingleton(Options.Create(new OutboxDispatchOptions { Enabled = dispatchEnabled, IntervalSeconds = 5 }));
        var provider = services.BuildServiceProvider();

        return new OutboxDispatchWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<IOptions<MessagingOptions>>(),
            provider.GetRequiredService<IOptions<OutboxDispatchOptions>>(),
            NullLogger<OutboxDispatchWorker>.Instance);
    }

    private static OutboxDispatchWorker CreateDrainWorker(
        ICommandBus sender,
        IFeatureFlagService featureFlags,
        IIntegrationEventPublisher publisher,
        ClaimOnceOutboxStore masterOutbox,
        ClaimOnceOutboxStore tenantOutbox)
    {
        var leader = Substitute.For<IMessagingSchedulerLeader>();
        leader.TryLeadCycleAsync(Arg.Any<CancellationToken>()).Returns(Result.Success());

        var services = new ServiceCollection();
        services.AddSingleton(sender);
        services.AddSingleton(featureFlags);
        services.AddSingleton(publisher);
        services.AddScoped<IMessagingSchedulerLeader>(_ => leader);
        services.AddScoped(_ => new MasterOutboxDispatchStore(masterOutbox));
        services.AddScoped<IIntegrationOutboxStore>(_ => tenantOutbox);
        services.AddScoped<ITenantContextAccessor, TenantContextAccessor>();
        services.AddSingleton(Options.Create(new MessagingOptions { Enabled = true }));
        services.AddSingleton(Options.Create(new OutboxDispatchOptions { Enabled = true, IntervalSeconds = 5 }));
        var provider = services.BuildServiceProvider();

        return new OutboxDispatchWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<IOptions<MessagingOptions>>(),
            provider.GetRequiredService<IOptions<OutboxDispatchOptions>>(),
            NullLogger<OutboxDispatchWorker>.Instance);
    }

    private sealed class ClaimOnceOutboxStore : IIntegrationOutboxStore
    {
        private readonly Queue<IntegrationOutboxMessage> _pending;

        public ClaimOnceOutboxStore(IEnumerable<IntegrationOutboxMessage> pending) =>
            _pending = new Queue<IntegrationOutboxMessage>(pending);

        public Task<IntegrationOutboxMessage?> TryClaimNextAsync(DateTime utcNow, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_pending.Count == 0)
            {
                return Task.FromResult<IntegrationOutboxMessage?>(null);
            }

            var line = _pending.Dequeue();
            line.MarkInProgress(utcNow).IsSuccess.Should().BeTrue();
            return Task.FromResult<IntegrationOutboxMessage?>(line);
        }

        public Task MarkPublishedAsync(IntegrationOutboxMessage message, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task RequeueAsync(IntegrationOutboxMessage message, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<int> ReclaimStaleAsync(DateTime utcNow, TimeSpan inProgressTimeout, CancellationToken cancellationToken = default) =>
            Task.FromResult(0);

        public Task<IntegrationOutboxMessage?> GetByEventIdAsync(Guid eventId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IntegrationOutboxMessage?>(null);

        public Task<IReadOnlyList<IntegrationOutboxMessage>> ListDeadLettersAsync(int limit, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IntegrationOutboxMessage>>([]);

        public Task<bool> ExistsPendingReprocessForOriginalEventAsync(Guid originalEventId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<Result> UpdateAsync(IntegrationOutboxMessage message, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());
    }
}