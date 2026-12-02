namespace IntelligenceEngine.Slices.Store;

/// <summary>
/// Configuration for the store slice, selecting which backend provider to use.
/// </summary>
public sealed class StoreSliceConfig
{
    /// <summary>
    /// Backend provider: "sqlite" (default) or "inmemory" (for tests).
    /// </summary>
    public string Backend { get; init; } = "sqlite";

    /// <summary>
    /// Connection string used when <see cref="Backend"/> is "sqlite".
    /// </summary>
    public string ConnectionString { get; init; } = "Data Source=assets.db";
}
