using BuildingBlocks.Application.Persistence;

namespace Agents.Application.Abstractions;

/// <summary>
/// Coordena o commit transacional do bounded context Agents.
/// </summary>
public interface IAgentsUnitOfWork : IUnitOfWork
{
}
