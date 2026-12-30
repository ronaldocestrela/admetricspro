using Agents.Application.Runs.Commands.ScheduleMonthlySiteAudits;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Messaging.Scheduling;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Application.Tenants.Queries.GetTenantAgentUsageCeilings;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Infrastructure.MultiTenancy;
using FluentAssertions;
using Master.Application.Tenants.Queries.GetTenantDetails;
using Master.Application.Tenants.Queries.GetTenants;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using WebApi.Background;
using Xunit;
using BuildGeoReportCommand = global::SiteIntelligence.Application.Reports.Commands.BuildGeoReport.BuildGeoReportCommand;
using BuildSeoReportCommand = global::SiteIntelligence.Application.Reports.Commands.BuildSeoReport.BuildSeoReportCommand;

namespace UnitTests.Backend.Agents;

/// <summary>
/// Testes do worker de agenda mensal de auditoria SEO/GEO.
/// </summary>
public sealed class SiteAuditScheduleWorkerTests
{
    /// <summary>
    /// Sem lease o ciclo é ignorado e nenhum tenant é percorrido.
    /// </summary>
    [Fact]
    public async Task RunCycleAsync_SemLease_DeveIgnorarCiclo()
    {
        var sender = Substitute.For<ICommandBus>();
        var leader = Substitute.For<IMessagingSchedulerLeader>();
        leader.TryLeadCycleAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Failure(MessagingErrors.LeaseNotAcquired));

        var worker = CreateWorker(sender, messagingEnabled: true, leader, tenantProvider: null);
        await worker.RunCycleAsync(CancellationToken.None);

        await sender.DidNotReceive().SendAsync(Arg.Any<GetTenantsQuery>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Apenas tenants Active e Trial recebem o comando de agenda.
    /// </summary>
    [Fact]
    public async Task RunCycleAsync_SomenteTenantsActiveOuTrial()
    {
        var tenantActive = Guid.NewGuid();
        var tenantTrial = Guid.NewGuid();
        var tenantSuspended = Guid.NewGuid();

        var catalogSender = Substitute.For<ICommandBus>();
        catalogSender.SendAsync(Arg.Any<GetTenantsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result<IReadOnlyList<TenantDetailsResponse>>.Success(
            [
                CreateTenant(tenantActive, "Active"),
                CreateTenant(tenantTrial, "Trial"),
                CreateTenant(tenantSuspended, "Suspended"),
            ]));

        var scheduledTenants = new List<Guid>();
        var tenantServices = BuildTenantServices(scheduledTenants);
        var worker = CreateWorker(catalogSender, messagingEnabled: false, leader: null, tenantServices);
        await worker.RunCycleAsync(CancellationToken.None);

        scheduledTenants.Should().BeEquivalentTo([tenantActive, tenantTrial]);
    }

    /// <summary>
    /// O tick só envia o comando de agenda; não dispara crawl nem montagem de relatório.
    /// </summary>
    [Fact]
    public async Task RunCycleAsync_NaoDeveChamarCrawlerNoTick()
    {
        var tenantId = Guid.NewGuid();
        var catalogSender = Substitute.For<ICommandBus>();
        catalogSender.SendAsync(Arg.Any<GetTenantsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result<IReadOnlyList<TenantDetailsResponse>>.Success([CreateTenant(tenantId, "Active")]));

        ICommandBus? tenantBus = null;
        var tenantServices = new ServiceCollection();
        tenantServices.AddScoped<ITenantContextAccessor, TenantContextAccessor>();
        tenantServices.AddScoped<ICommandBus>(_ =>
        {
            tenantBus = Substitute.For<ICommandBus>();
            tenantBus.SendAsync(Arg.Any<GetTenantAgentUsageCeilingsQuery>(), Arg.Any<CancellationToken>())
                .Returns(Result<TenantAgentUsageCeilingsDto>.Success(new("Pro", 1_000_000, 200, 1_800, 100)));
            tenantBus.SendAsync(Arg.Any<ScheduleMonthlySiteAuditsCommand>(), Arg.Any<CancellationToken>())
                .Returns(Result<ScheduleMonthlySiteAuditsDto>.Success(new(0, 0)));
            return tenantBus;
        });
        using var tenantProvider = tenantServices.BuildServiceProvider();

        var worker = CreateWorker(catalogSender, messagingEnabled: false, leader: null, tenantProvider);
        await worker.RunCycleAsync(CancellationToken.None);

        tenantBus.Should().NotBeNull();
        await tenantBus!.Received(1).SendAsync(Arg.Any<ScheduleMonthlySiteAuditsCommand>(), Arg.Any<CancellationToken>());
        await tenantBus.DidNotReceive().SendAsync(
            Arg.Any<BuildSeoReportCommand>(),
            Arg.Any<CancellationToken>());
        await tenantBus.DidNotReceive().SendAsync(
            Arg.Any<BuildGeoReportCommand>(),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Papel Api não registra laços de scheduler.
    /// </summary>
    [Fact]
    public void HostRoleApi_NaoDeveRegistrarWorkersDeScheduler()
    {
        MessagingHostRolePolicy.ShouldRegisterSchedulerWorkers(MessagingHostRole.Api).Should().BeFalse();
        MessagingHostRolePolicy.ShouldRegisterSchedulerWorkers(MessagingHostRole.Scheduler).Should().BeTrue();
        MessagingHostRolePolicy.ShouldRegisterSchedulerWorkers(MessagingHostRole.All).Should().BeTrue();
    }

    private static ServiceProvider BuildTenantServices(List<Guid> scheduledTenants)
    {
        var tenantServices = new ServiceCollection();
        tenantServices.AddScoped<ITenantContextAccessor, TenantContextAccessor>();
        tenantServices.AddScoped<ICommandBus>(sp =>
        {
            var accessor = sp.GetRequiredService<ITenantContextAccessor>();
            scheduledTenants.Add(accessor.TenantContext.TenantId!.Value);
            var inner = Substitute.For<ICommandBus>();
            inner.SendAsync(Arg.Any<GetTenantAgentUsageCeilingsQuery>(), Arg.Any<CancellationToken>())
                .Returns(Result<TenantAgentUsageCeilingsDto>.Success(new("Pro", 1_000_000, 200, 1_800, 100)));
            inner.SendAsync(Arg.Any<ScheduleMonthlySiteAuditsCommand>(), Arg.Any<CancellationToken>())
                .Returns(Result<ScheduleMonthlySiteAuditsDto>.Success(new(2, 0)));
            return inner;
        });
        return tenantServices.BuildServiceProvider();
    }

    private static SiteAuditScheduleWorker CreateWorker(
        ICommandBus catalogSender,
        bool messagingEnabled,
        IMessagingSchedulerLeader? leader,
        ServiceProvider? tenantProvider)
    {
        var scopeFactory = new WorkerTestScopeFactory(catalogSender, messagingEnabled, leader, tenantProvider);
        return new SiteAuditScheduleWorker(
            scopeFactory,
            Options.Create(new SiteAuditScheduleOptions { Enabled = true, IntervalSeconds = 900 }),
            NullLogger<SiteAuditScheduleWorker>.Instance);
    }

    private static TenantDetailsResponse CreateTenant(Guid id, string status) =>
        new(id, "Co", "00000000000000", "sub", status, "Pro", null, DateTime.UtcNow);

    private sealed class AlwaysEnabledMessagingFeatureGate : IMessagingFeatureGate
    {
        /// <inheritdoc />
        public bool IsEnabled => true;
    }

    private sealed class AlwaysDisabledMessagingFeatureGate : IMessagingFeatureGate
    {
        /// <inheritdoc />
        public bool IsEnabled => false;
    }

    private sealed class WorkerTestScopeFactory : IServiceScopeFactory
    {
        private readonly ICommandBus _catalogSender;
        private readonly bool _messagingEnabled;
        private readonly IMessagingSchedulerLeader? _leader;
        private readonly ServiceProvider? _tenantProvider;
        private int _scopeCount;

        public WorkerTestScopeFactory(
            ICommandBus catalogSender,
            bool messagingEnabled,
            IMessagingSchedulerLeader? leader,
            ServiceProvider? tenantProvider)
        {
            _catalogSender = catalogSender;
            _messagingEnabled = messagingEnabled;
            _leader = leader;
            _tenantProvider = tenantProvider;
        }

        public IServiceScope CreateScope()
        {
            if (Interlocked.Increment(ref _scopeCount) == 1)
            {
                var catalog = new ServiceCollection();
                catalog.AddScoped(_ => _catalogSender);
                catalog.AddSingleton<IMessagingFeatureGate>(
                    _messagingEnabled
                        ? new AlwaysEnabledMessagingFeatureGate()
                        : new AlwaysDisabledMessagingFeatureGate());
                if (_leader is not null)
                {
                    catalog.AddScoped(_ => _leader);
                }

                return catalog.BuildServiceProvider().CreateScope();
            }

            if (_tenantProvider is null)
            {
                throw new InvalidOperationException("Tenant provider required.");
            }

            return _tenantProvider.CreateScope();
        }
    }
}
