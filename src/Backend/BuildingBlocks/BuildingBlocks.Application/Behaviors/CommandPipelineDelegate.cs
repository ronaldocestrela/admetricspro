namespace BuildingBlocks.Application.Behaviors;

/// <summary>
/// Continues the in-process command pipeline after a behavior completes.
/// </summary>
/// <typeparam name="TResponse">The response type produced by the handler.</typeparam>
/// <param name="cancellationToken">Token used to cancel the operation.</param>
/// <returns>The pipeline response.</returns>
public delegate Task<TResponse> CommandPipelineDelegate<TResponse>(CancellationToken cancellationToken);
