using BuildingBlocks.Application.Behaviors;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using Master.Application.Auditing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using RequireTenantPermissionAttribute = Tenants.Application.Rbac.Attributes.RequireTenantPermissionAttribute;
using Tenants.Application.Rbac.Behaviors;
using Tenants.Application.Rbac.Models;
using Tenants.Application.Rbac.Services;
using Xunit;

namespace UnitTests.Backend.Messaging;

/// <summary>
/// Testes do <see cref="ICommandBus"/> para RBAC e auditoria de impersonação, sempre devolvendo <see cref="Result"/>.
/// </summary>
public sealed class CommandBusAuthorizationAndAuditTests
{
    /// <summary>
    /// Comando protegido usado para recusa de autorização.
    /// </summary>
    [RequireTenantPermissionAttribute(TenantPermission.ManageSquads)]
    public sealed record GuardedSquadCommand : ICommand<Guid>;

    /// <summary>
    /// Handler que não deve executar quando o RBAC recusa.
    /// </summary>
    public sealed class GuardedSquadCommandHandler : ICommandHandler<GuardedSquadCommand, Guid>
    {
        /// <summary>
        /// Indica se o handler chegou a executar.
        /// </summary>
        public static bool Invoked { get; set; }

        /// <inheritdoc />
        public Task<Result<Guid>> Handle(GuardedSquadCommand command, CancellationToken cancellationToken)
        {
            Invoked = true;
            return Task.FromResult(Result<Guid>.Success(Guid.NewGuid()));
        }
    }

    /// <summary>
    /// Comando simples usado no cenário de auditoria.
    /// </summary>
    public sealed record AuditedCommand : ICommand;

    /// <summary>
    /// RBAC recusa com <see cref="Result"/> de autorização e não chama o invocador.
    /// </summary>
    [Fact]
    public async Task SendAsync_WhenRbacDenies_ShouldReturnForbiddenWithoutInvokingHandler()
    {
        GuardedSquadCommandHandler.Invoked = false;
        var user = Substitute.For<ICurrentUserContext>();
        user.UserId.Returns(Guid.NewGuid());
        var evaluator = Substitute.For<IPermissionEvaluator>();
        evaluator.HasPermissionAsync(Arg.Any<Guid>(), TenantPermission.ManageSquads, Arg.Any<PermissionContext>(), Arg.Any<CancellationToken>())
            .Returns(Result<bool>.Success(false));

        var invoker = Substitute.For<ICommandInvoker>();
        var services = new ServiceCollection();
        services.AddSingleton(user);
        services.AddSingleton(evaluator);
        services.AddSingleton(invoker);
        services.AddTransient(typeof(ICommandPipelineBehavior<,>), typeof(TenantAuthorizationBehavior<,>));
        services.AddTransient<ICommandBus, CommandBus>();
        var bus = services.BuildServiceProvider().GetRequiredService<ICommandBus>();

        var result = await bus.SendAsync(new GuardedSquadCommand());

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        GuardedSquadCommandHandler.Invoked.Should().BeFalse();
        await invoker.DidNotReceiveWithAnyArgs().InvokeAsync<Result<Guid>>(default!, default);
    }

    /// <summary>
    /// Impersonação continua gravando auditoria depois do handler, sem alterar o Result.
    /// </summary>
    [Fact]
    public async Task SendAsync_WhenImpersonated_ShouldAuditAndReturnHandlerResult()
    {
        var impersonation = Substitute.For<IImpersonationContext>();
        impersonation.IsImpersonated.Returns(true);
        impersonation.OriginalSuperAdminId.Returns(Guid.NewGuid());
        impersonation.SupportTicketId.Returns("SUP-1");
        impersonation.TargetTenantId.Returns(Guid.NewGuid());

        var audit = Substitute.For<IMasterAuditService>();
        audit.RecordAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<IEnumerable<string>?>(),
                Arg.Any<CancellationToken>())
            .Returns(Result<Guid>.Success(Guid.NewGuid()));

        var invoker = Substitute.For<ICommandInvoker>();
        invoker.InvokeAsync<Result>(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var services = new ServiceCollection();
        services.AddSingleton(impersonation);
        services.AddSingleton(audit);
        services.AddLogging();
        services.AddSingleton(invoker);
        services.AddTransient(typeof(ICommandPipelineBehavior<,>), typeof(AuditImpersonationBehavior<,>));
        services.AddTransient<ICommandBus, CommandBus>();
        var bus = services.BuildServiceProvider().GetRequiredService<ICommandBus>();

        var result = await bus.SendAsync(new AuditedCommand());

        result.IsSuccess.Should().BeTrue();
        await audit.Received(1).RecordAsync(
            Arg.Is<string>(action => action.Contains("AuditedCommand", StringComparison.Ordinal)),
            Arg.Any<string>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            impersonation.TargetTenantId,
            Arg.Any<string?>(),
            Arg.Any<IEnumerable<string>?>(),
            Arg.Any<CancellationToken>());
    }
}
