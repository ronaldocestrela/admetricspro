using BuildingBlocks.Domain.Primitives;

namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// In-process dispatcher for commands and queries that must return <see cref="Result"/> immediately.
/// </summary>
public interface ICommandBus
{
    /// <summary>
    /// Dispatches a command that returns a non-generic <see cref="Result"/>.
    /// </summary>
    /// <param name="command">The command to execute.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Success or a typed business failure.</returns>
    Task<Result> SendAsync(ICommand command, CancellationToken cancellationToken = default);

    /// <summary>
    /// Dispatches a command that returns <see cref="Result{TResponse}"/>.
    /// </summary>
    /// <typeparam name="TResponse">The payload type returned on success.</typeparam>
    /// <param name="command">The command to execute.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Success with payload or a typed business failure.</returns>
    Task<Result<TResponse>> SendAsync<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default);

    /// <summary>
    /// Dispatches a query that returns <see cref="Result{TResponse}"/>.
    /// </summary>
    /// <typeparam name="TResponse">The payload type returned on success.</typeparam>
    /// <param name="query">The query to execute.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Success with payload or a typed business failure.</returns>
    Task<Result<TResponse>> QueryAsync<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Dispatches a query through the same pipeline as <see cref="QueryAsync{TResponse}"/>.
    /// </summary>
    /// <typeparam name="TResponse">The payload type returned on success.</typeparam>
    /// <param name="query">The query to execute.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Success with payload or a typed business failure.</returns>
    Task<Result<TResponse>> SendAsync<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default);
}
