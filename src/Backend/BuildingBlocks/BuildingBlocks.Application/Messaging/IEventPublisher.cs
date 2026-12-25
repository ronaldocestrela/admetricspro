namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// Publishes in-process notifications and domain events to local handlers.
/// </summary>
public interface IEventPublisher
{
    /// <summary>
    /// Publishes a notification to every matching in-process handler.
    /// </summary>
    /// <typeparam name="TNotification">The notification type.</typeparam>
    /// <param name="notification">The notification payload.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    Task PublishAsync<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
        where TNotification : class;

    /// <summary>
    /// Publishes a notification whose concrete type is known only at runtime.
    /// </summary>
    /// <param name="notification">The notification payload.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    Task PublishAsync(object notification, CancellationToken cancellationToken = default);
}
