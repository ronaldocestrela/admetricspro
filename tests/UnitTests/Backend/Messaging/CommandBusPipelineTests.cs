using BuildingBlocks.Application.Behaviors;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Xunit;

namespace UnitTests.Backend.Messaging;

/// <summary>
/// Testes do pipeline <see cref="ICommandBus"/> que preserva <see cref="Result"/> sem o motor Wolverine.
/// </summary>
public sealed class CommandBusPipelineTests
{
    /// <summary>
    /// Comando de teste com validador obrigatório.
    /// </summary>
    public sealed record GuardedCommand(string Name) : ICommand;

    /// <summary>
    /// Validador do comando de teste.
    /// </summary>
    public sealed class GuardedCommandValidator : AbstractValidator<GuardedCommand>
    {
        /// <summary>
        /// Inicializa as regras de validação.
        /// </summary>
        public GuardedCommandValidator()
        {
            RuleFor(x => x.Name).NotEmpty();
        }
    }

    /// <summary>
    /// Handler de teste que registra se foi invocado.
    /// </summary>
    public sealed class GuardedCommandHandler : ICommandHandler<GuardedCommand>
    {
        /// <summary>
        /// Indica se o handler chegou a executar.
        /// </summary>
        public static bool Invoked { get; set; }

        /// <inheritdoc />
        public Task<Result> Handle(GuardedCommand command, CancellationToken cancellationToken)
        {
            Invoked = true;
            return Task.FromResult(Result.Success());
        }
    }

    /// <summary>
    /// Validação inválida devolve <see cref="ValidationError"/> e não chama o invocador.
    /// </summary>
    [Fact]
    public async Task SendAsync_WhenValidationFails_ShouldReturnValidationResultWithoutInvokingHandler()
    {
        GuardedCommandHandler.Invoked = false;
        var invoker = Substitute.For<ICommandInvoker>();
        var services = new ServiceCollection();
        services.AddSingleton(invoker);
        services.AddTransient<IValidator<GuardedCommand>, GuardedCommandValidator>();
        services.AddTransient(typeof(ICommandPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddTransient<ICommandBus, CommandBus>();
        var provider = services.BuildServiceProvider();
        var bus = provider.GetRequiredService<ICommandBus>();

        var result = await bus.SendAsync(new GuardedCommand(""));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().BeOfType<ValidationError>();
        GuardedCommandHandler.Invoked.Should().BeFalse();
        await invoker.DidNotReceiveWithAnyArgs().InvokeAsync<Result>(default!, default);
    }

    /// <summary>
    /// Comando válido atravessa o pipeline e devolve o <see cref="Result"/> do handler.
    /// </summary>
    [Fact]
    public async Task SendAsync_WhenValidationPasses_ShouldReturnHandlerResult()
    {
        var invoker = Substitute.For<ICommandInvoker>();
        invoker.InvokeAsync<Result>(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var services = new ServiceCollection();
        services.AddSingleton(invoker);
        services.AddTransient<IValidator<GuardedCommand>, GuardedCommandValidator>();
        services.AddTransient(typeof(ICommandPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddTransient<ICommandBus, CommandBus>();
        var bus = services.BuildServiceProvider().GetRequiredService<ICommandBus>();

        var result = await bus.SendAsync(new GuardedCommand("ok"));

        result.IsSuccess.Should().BeTrue();
        await invoker.Received(1).InvokeAsync<Result>(Arg.Any<GuardedCommand>(), Arg.Any<CancellationToken>());
    }
}
