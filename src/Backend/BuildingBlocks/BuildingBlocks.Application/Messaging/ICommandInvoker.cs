using BuildingBlocks.Domain.Primitives;

namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// Invokes the handler discovered for a command or query after the <see cref="Result"/> pipeline.
/// </summary>
public interface ICommandInvoker
{
    /// <summary>
    /// Executes the handler for <paramref name="message"/> and returns the typed response.
    /// </summary>
    /// <typeparam name="TResponse">The response type produced by the handler.</typeparam>
    /// <param name="message">The command or query instance.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The handler response.</returns>
    Task<TResponse> InvokeAsync<TResponse>(object message, CancellationToken cancellationToken = default);
}
