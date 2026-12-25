using Agents.Application.Abstractions;
using Agents.Application.Messaging;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using Agents.Infrastructure.DependencyInjection;
using Agents.Infrastructure.Persistence;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Messaging;
using BuildingBlocks.Infrastructure.DependencyInjection;
using BuildingBlocks.Infrastructure.Emails;
using BuildingBlocks.Infrastructure.Messaging;
using BuildingBlocks.Infrastructure.MultiTenancy;
using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.Messaging.Contracts;
using BuildingBlocks.Messaging.DependencyInjection;
using FluentAssertions;
using IntegrationTests.Infrastructure;
using IntegrationTests.Messaging;
using MassTransit;
using Master.Application.DependencyInjection;
using Master.Domain.FeatureFlags;
using Master.Domain.Tenants;
using Master.Infrastructure.Extensions;
using Master.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using WebApi.AgentsFlags;
using Wolverine;
using WebApi.Background;
using WebApi.Configuration;
using WebApi.Messaging;

namespace IntegrationTests.Agents;

/// <summary>
/// Circuito SQL → dispatcher → RabbitMQ → consumidor de <c>agents.run.requested.v1</c>.
/// </summary>
[Collection(MessagingSqlRabbitCollection.Name)]
public sealed class AgentRunRequestedCircuitTests(SqlServerFixture sqlFixture, RabbitMqFixture rabbitFixture)
{
    /// <summary>
    /// A corrida enfileirada chega a Succeeded e a reentrega não duplica o efeito.
    /// </summary>
    [Fact]
    public async Task RunRequested_DeveConcluirCorridaEIgnorarReentrega()
    {
        var masterConnection = AgentsTestDatabase.WithDatabase(sqlFixture.ConnectionString, $"Master_AgentsRun_{Guid.NewGuid():N}");
        var tenantConnection = AgentsTestDatabase.WithDatabase(sqlFixture.ConnectionString, $"Tenant_AgentsRun_{Guid.NewGuid():N}");
        await AgentsTestDatabase.EnsureDatabaseCreatedAsync(masterConnection);
        await AgentsTestDatabase.EnsureDatabaseCreatedAsync(tenantConnection);

        Guid tenantId;
        await using (var masterSeed = CreateMasterContext(masterConnection))
        {
            await masterSeed.Database.MigrateAsync();
            var tenant = Tenant.Create("Agents Run Lab", "12345678901234", "agentsrun").Value;
            tenantId = tenant.Id.Value;
            masterSeed.Tenants.Add(tenant);
            await EnableStudioAndSeoAsync(masterSeed);
            await masterSeed.SaveChangesAsync();
        }

        await using (var operational = CreateOperationalContext(tenantConnection))
        {
            await operational.Database.MigrateAsync();
        }

        var migrator = new AgentsSchemaMigrator(new IntegrationTests.Agents.FakeTenantConnectionResolver(
            new Dictionary<Guid, string> { [tenantId] = tenantConnection }));
        (await migrator.ApplyAsync(tenantConnection, CancellationToken.None)).IsSuccess.Should().BeTrue();

        var run = AgentRun.Queue(Guid.NewGuid(), AgentKind.Seo, "circuit-key", Guid.NewGuid()).Value;
        var outbox = AgentRunRequestedOutboxFactory.Create(tenantId, run, DateTime.UtcNow).Value;
        await using (var agents = new AgentsDbContext(AgentsDbContext.CreateOptions(tenantConnection)))
        {
            await agents.AgentRuns.AddAsync(run);
            await agents.IntegrationOutboxMessages.AddAsync(outbox);
            await agents.SaveChangesAsync();
        }

        var connectionMap = new Dictionary<Guid, string> { [tenantId] = tenantConnection };
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Messaging:Enabled"] = "true",
                ["Messaging:Dispatch:Enabled"] = "true",
                ["Messaging:Dispatch:IntervalSeconds"] = "5",
                ["RabbitMQ:Host"] = rabbitFixture.HostName,
                ["RabbitMQ:Port"] = rabbitFixture.AmqpPort.ToString(),
                ["RabbitMQ:VirtualHost"] = "/",
                ["RabbitMQ:Username"] = rabbitFixture.Username,
                ["RabbitMQ:Password"] = rabbitFixture.Password,
                ["Email:Provider"] = "InMemory",
            })
            .Build();

        var host = Host.CreateDefaultBuilder()
            .UseEnvironment(Environments.Development)
            .UseWolverine(opts =>
            {
                WolverineInProcessDiscovery.Configure(
                    opts,
                    typeof(Master.Application.DependencyInjection.MasterApplicationServiceCollectionExtensions).Assembly,
                    typeof(global::Agents.Application.Runs.Commands.EnqueueAgentRun.EnqueueAgentRunCommand).Assembly);
            })
            .ConfigureServices(services =>
            {
                services.AddSingleton<IConfiguration>(configuration);
                services.AddLogging();
                services.AddMultiTenancy();
                services.AddSingleton<IMessagingFeatureGate, ConfigurationMessagingFeatureGate>();
                services.AddEmailInfrastructure(configuration);
                services.AddMasterCatalog(masterConnection);
                services.AddScoped<ITenantConnectionResolver>(sp =>
                    new AccessorBackedTenantConnectionResolver(
                        sp.GetRequiredService<ITenantContextAccessor>(),
                        connectionMap));
                services.AddMasterApplication();
                services.AddAgentsModule(configuration);
                services.AddInProcessMessagingAdapters();
                services.RemoveAll<IAgentsFeaturePolicy>();
                services.AddScoped<IAgentsFeaturePolicy, AgentsFeatureFlagPolicy>();
                services.AddTenantPersistence<TenantDbContext>();
                services.AddTenantMessagingStores();
                services.AddMessagingSchedulerLeadership(configuration);
                services.Configure<MessagingOptions>(configuration.GetSection(MessagingOptions.SectionName));
                services.Configure<OutboxDispatchOptions>(configuration.GetSection(OutboxDispatchOptions.SectionName));
                services.Configure<AgentRunConsumerOptions>(configuration.GetSection(AgentRunConsumerOptions.SectionName));
                services.AddAdMetricsMessaging(
                    configuration,
                    AdMetricsMessagingRegistrationMode.Full,
                    bus => bus.AddConsumer<AgentRunRequestedConsumer>(),
                    (context, cfg) =>
                    {
                        cfg.ReceiveEndpoint(AgentRunRequestedConsumer.ConsumerName, endpoint =>
                        {
                            endpoint.ConfigureConsumeTopology = false;
                            endpoint.Bind("admetricspro.integration", bind =>
                            {
                                bind.ExchangeType = "topic";
                                bind.RoutingKey = AgentsIntegrationMessageTypes.RunRequested;
                            });
                            endpoint.ConfigureConsumer<AgentRunRequestedConsumer>(context);
                        });
                    });
                services.AddSingleton<OutboxDispatchWorker>();
            })
            .Build();

        await host.StartAsync();

        try
        {
            var worker = host.Services.GetRequiredService<OutboxDispatchWorker>();
            await worker.RunCycleAsync(CancellationToken.None);

            await WaitForSucceededAsync(tenantConnection, run.Id, TimeSpan.FromSeconds(90));

            await using (var verify = new AgentsDbContext(AgentsDbContext.CreateOptions(tenantConnection)))
            {
                var persisted = await verify.AgentRuns.AsNoTracking().SingleAsync(item => item.Id == run.Id);
                persisted.Status.Should().Be(AgentRunStatus.Succeeded);

                var proposal = await verify.AgentProposals.AsNoTracking().SingleAsync(item => item.RunId == run.Id);
                proposal.Status.Should().Be(ProposalStatus.PendingApproval);
                proposal.Version.Should().Be(1);
                proposal.WorkspaceId.Should().Be(run.WorkspaceId);
                proposal.Kind.Should().Be(run.Kind);
                proposal.PayloadJson.Should().Be("""{"schema":"agents.fake.v1"}""");
            }

            await using var operationalVerify = CreateOperationalContext(tenantConnection);
            var inbox = await operationalVerify.IntegrationInboxMessages
                .AsNoTracking()
                .SingleOrDefaultAsync(item =>
                    item.EventId == outbox.EventId && item.ConsumerName == AgentRunRequestedConsumer.ConsumerName);
            inbox.Should().NotBeNull();

            await using var publishScope = host.Services.CreateAsyncScope();
            var publishEndpoint = publishScope.ServiceProvider.GetRequiredService<IPublishEndpoint>();
            await publishEndpoint.Publish(
                new IntegrationEventTransportMessage
                {
                    Json = outbox.PayloadJson,
                    MessageType = outbox.MessageType,
                    EventId = outbox.EventId,
                    TenantId = tenantId,
                },
                context =>
                {
                    context.SetRoutingKey(outbox.MessageType);
                    context.Headers.Set("message-id", outbox.EventId.ToString());
                    context.Headers.Set("message-type", outbox.MessageType);
                });

            await Task.Delay(TimeSpan.FromSeconds(5));
            await using var afterRedelivery = new AgentsDbContext(AgentsDbContext.CreateOptions(tenantConnection));
            (await afterRedelivery.AgentRuns.AsNoTracking().SingleAsync(item => item.Id == run.Id))
                .Status.Should().Be(AgentRunStatus.Succeeded);
            (await afterRedelivery.AgentProposals.AsNoTracking().CountAsync(item => item.RunId == run.Id))
                .Should().Be(1);
        }
        finally
        {
            await host.StopAsync();
        }
    }

    private static async Task WaitForSucceededAsync(string connectionString, Guid runId, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow.Add(timeout);
        while (DateTime.UtcNow < deadline)
        {
            await using var context = new AgentsDbContext(AgentsDbContext.CreateOptions(connectionString));
            var run = await context.AgentRuns.AsNoTracking().SingleOrDefaultAsync(item => item.Id == runId);
            if (run?.Status == AgentRunStatus.Succeeded)
            {
                return;
            }

            if (run?.Status == AgentRunStatus.Failed)
            {
                throw new InvalidOperationException(
                    $"Consumidor de agents.run.requested.v1 falhou a corrida com {run.FailureCode}.");
            }

            await Task.Delay(500);
        }

        throw new TimeoutException("Consumidor de agents.run.requested.v1 não concluiu a corrida a tempo.");
    }

    private static async Task EnableStudioAndSeoAsync(MasterDbContext master)
    {
        var keys = new[]
        {
            MasterCatalogFeatureFlagKeys.AgentsStudio,
            MasterCatalogFeatureFlagKeys.AgentsSeo,
        };
        var flags = await master.FeatureFlags.Where(flag => keys.Contains(flag.Key)).ToListAsync();
        var utcNow = DateTime.UtcNow;
        foreach (var flag in flags)
        {
            flag.Enable("integration-test", utcNow);
        }
    }

    private static MasterDbContext CreateMasterContext(string connectionString) =>
        new(new DbContextOptionsBuilder<MasterDbContext>()
            .UseSqlServer(connectionString)
            .ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning))
            .Options);

    private static TenantOperationalDbContext CreateOperationalContext(string connectionString) =>
        new(new DbContextOptionsBuilder<TenantOperationalDbContext>()
            .UseSqlServer(connectionString)
            .ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning))
            .Options);
}
