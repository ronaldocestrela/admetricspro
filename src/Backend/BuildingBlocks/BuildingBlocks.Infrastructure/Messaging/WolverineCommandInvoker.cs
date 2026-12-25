using BuildingBlocks.Application.Messaging;
using Wolverine;

namespace BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// Invokes in-process handlers through Wolverine <see cref="IMessageBus"/>.
/// </summary>
public sealed class WolverineCommandInvoker : ICommandInvoker
{
    private readonly IMessageBus _messageBus;

    /// <summary>
    /// Initializes a new instance of the <see cref="WolverineCommandInvoker"/> class.
    /// </summary>
    /// <param name="messageBus">Wolverine bus used only as an in-process mediator.</param>
    public WolverineCommandInvoker(IMessageBus messageBus)
    {
        _messageBus = messageBus ?? throw new ArgumentNullException(nameof(messageBus));
    }

    /// <inheritdoc />
    public Task<TResponse> InvokeAsync<TResponse>(object message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        return _messageBus.InvokeAsync<TResponse>(message, cancellationToken);
    }
}
