using BuildingBlocks.Application.Persistence;

namespace SiteIntelligence.Application.Abstractions;

/// <summary>
/// Coordena o commit transacional do bounded context SiteIntelligence.
/// </summary>
public interface ISiteIntelligenceUnitOfWork : IUnitOfWork
{
}
