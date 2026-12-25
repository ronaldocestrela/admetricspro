using System.Collections;
using System.Reflection;
using BuildingBlocks.Application.Behaviors;
using BuildingBlocks.Domain.Primitives;
using Microsoft.Extensions.DependencyInjection;

namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// Dispatches commands and queries through the <see cref="Result"/> pipeline and then to <see cref="ICommandInvoker"/>.
/// </summary>
public sealed class CommandBus : ICommandBus
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ICommandInvoker _invoker;

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandBus"/> class.
    /// </summary>
    /// <param name="serviceProvider">Scoped provider used to resolve pipeline behaviors.</param>
    /// <param name="invoker">Handler invoker executed after the pipeline succeeds.</param>
    public CommandBus(IServiceProvider serviceProvider, ICommandInvoker invoker)
    {
        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        _invoker = invoker ?? throw new ArgumentNullException(nameof(invoker));
    }

    /// <inheritdoc />
    public Task<Result> SendAsync(ICommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return ExecuteAsync<Result>(command, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<TResponse>> SendAsync<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return ExecuteAsync<Result<TResponse>>(command, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<TResponse>> QueryAsync<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        return ExecuteAsync<Result<TResponse>>(query, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<TResponse>> SendAsync<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default)
        => QueryAsync(query, cancellationToken);

    private Task<TResponse> ExecuteAsync<TResponse>(object request, CancellationToken cancellationToken)
    {
        var requestType = request.GetType();
        var behaviorType = typeof(ICommandPipelineBehavior<,>).MakeGenericType(requestType, typeof(TResponse));
        var behaviors = ((IEnumerable)_serviceProvider.GetServices(behaviorType)).Cast<object>().Reverse().ToList();

        CommandPipelineDelegate<TResponse> next = ct => _invoker.InvokeAsync<TResponse>(request, ct);

        foreach (var behavior in behaviors)
        {
            var current = next;
            var captured = behavior;
            next = ct => InvokeBehavior<TResponse>(captured, request, current, ct);
        }

        return next(cancellationToken);
    }

    private static Task<TResponse> InvokeBehavior<TResponse>(
        object behavior,
        object request,
        CommandPipelineDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var method = behavior.GetType().GetMethod(nameof(ICommandPipelineBehavior<object, TResponse>.Handle))
            ?? throw new InvalidOperationException($"Pipeline behavior '{behavior.GetType().FullName}' does not expose Handle.");

        var result = method.Invoke(behavior, [request, next, cancellationToken]);
        return result as Task<TResponse>
            ?? throw new InvalidOperationException($"Pipeline behavior '{behavior.GetType().FullName}' did not return Task<{typeof(TResponse).Name}>.");
    }
}
