using BuildingBlocks.Application.Messaging;
using Wolverine;

namespace BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// Publica notificações in-process e aguarda os handlers locais do Wolverine.
/// </summary>
public sealed class WolverineEventPublisher : IEventPublisher
{
    private readonly IMessageBus _messageBus;

    /// <summary>
    /// Initializes a new instance of the <see cref="WolverineEventPublisher"/> class.
    /// </summary>
    /// <param name="messageBus">Wolverine bus used only as an in-process publisher.</param>
    public WolverineEventPublisher(IMessageBus messageBus)
    {
        _messageBus = messageBus ?? throw new ArgumentNullException(nameof(messageBus));
    }

    /// <inheritdoc />
    public async Task PublishAsync<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
        where TNotification : class
    {
        ArgumentNullException.ThrowIfNull(notification);
        await _messageBus.InvokeAsync(notification, cancellationToken);
    }

    /// <inheritdoc />
    public async Task PublishAsync(object notification, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notification);
        await _messageBus.InvokeAsync(notification, cancellationToken);
    }
}
