namespace IntelligenceEngine.Core.Config;

/// <summary>
/// Configuration for the persistence / store stage.
/// </summary>
public sealed class StoreConfig
{
    /// <summary>Connection string used by the asset repository implementation.</summary>
    public string ConnectionString { get; init; } = string.Empty;

    /// <summary>
    /// When <c>true</c> the store stage will perform an upsert (insert-or-update).
    /// When <c>false</c> existing assets are not overwritten.
    /// </summary>
    public bool Upsert { get; init; } = true;

    /// <summary>Batch size for bulk-write operations.</summary>
    public int BatchSize { get; init; } = 100;
}
