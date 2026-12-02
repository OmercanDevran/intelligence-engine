using IntelligenceEngine.Core.Models;

namespace IntelligenceEngine.Slices.Store;

/// <summary>
/// Result returned by a store slice after persisting an asset.
/// </summary>
public sealed record StoreResult
{
    public required Asset Asset { get; init; }
    public bool WasInserted { get; init; }
    public bool WasUpdated { get; init; }
}
