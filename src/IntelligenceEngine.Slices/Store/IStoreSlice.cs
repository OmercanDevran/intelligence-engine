using IntelligenceEngine.Core.Interfaces;
using IntelligenceEngine.Core.Models;

namespace IntelligenceEngine.Slices.Store;

/// <summary>
/// Slice contract for persisting assets.
/// </summary>
public interface IStoreSlice : ISlice<Asset, StoreResult>
{
    /// <summary>Gets the underlying asset repository.</summary>
    IAssetRepository Repository { get; }
}
