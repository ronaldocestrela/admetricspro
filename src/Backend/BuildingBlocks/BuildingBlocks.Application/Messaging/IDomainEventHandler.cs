using BuildingBlocks.Domain.Abstractions;

namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// Wraps a domain event as an in-process notification.
/// </summary>
/// <typeparam name="TDomainEvent">The domain event type.</typeparam>
/// <param name="DomainEvent">The underlying domain event payload.</param>
public sealed record DomainEventNotification<TDomainEvent>(TDomainEvent DomainEvent)
    where TDomainEvent : IDomainEvent;

/// <summary>
/// Defines a handler for in-memory domain events wrapped as notifications.
/// </summary>
/// <typeparam name="TDomainEvent">The underlying domain event type.</typeparam>
public interface IDomainEventHandler<TDomainEvent>
    where TDomainEvent : IDomainEvent
{
    /// <summary>
    /// Handles the domain event notification.
    /// </summary>
    /// <param name="notification">The wrapped domain event.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    Task Handle(DomainEventNotification<TDomainEvent> notification, CancellationToken cancellationToken);
}
