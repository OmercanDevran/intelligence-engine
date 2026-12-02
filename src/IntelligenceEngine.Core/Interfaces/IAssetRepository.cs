using IntelligenceEngine.Core.Models;

namespace IntelligenceEngine.Core.Interfaces;

/// <summary>
/// Persistence contract for <see cref="Asset"/> aggregates.
/// </summary>
public interface IAssetRepository
{
    Task<Asset?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Asset?> GetByExternalIdAsync(string provider, string externalId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Asset>> ListByProviderAsync(string provider, int skip = 0, int take = 50, CancellationToken cancellationToken = default);
    Task<Asset> UpsertAsync(Asset asset, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
