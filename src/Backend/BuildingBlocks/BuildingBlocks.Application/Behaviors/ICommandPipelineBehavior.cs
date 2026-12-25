namespace BuildingBlocks.Application.Behaviors;

/// <summary>
/// Cross-cutting pipeline step that wraps command and query execution and preserves <c>Result</c> responses.
/// </summary>
/// <typeparam name="TRequest">The command or query type.</typeparam>
/// <typeparam name="TResponse">The response type, typically <c>Result</c> or <c>Result&lt;T&gt;</c>.</typeparam>
public interface ICommandPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    /// <summary>
    /// Executes the behavior and optionally continues the pipeline.
    /// </summary>
    /// <param name="request">The incoming command or query.</param>
    /// <param name="next">The continuation delegate for the next step.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The pipeline response.</returns>
    Task<TResponse> Handle(
        TRequest request,
        CommandPipelineDelegate<TResponse> next,
        CancellationToken cancellationToken);
}
