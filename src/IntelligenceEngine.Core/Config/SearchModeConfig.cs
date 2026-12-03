namespace IntelligenceEngine.Core.Config;

/// <summary>
/// Configuration for the search mode of the intelligence engine.
/// </summary>
public sealed class SearchModeConfig
{
    /// <summary>
    /// The search mode. Valid values: "normal", "deep-search", "deep-think".
    /// </summary>
    public string Mode { get; init; } = "normal";

    /// <summary>
    /// Number of sub-queries to generate in deep-search mode.
    /// </summary>
    public int SubQueryCount { get; init; } = 3;

    /// <summary>
    /// Maximum number of sources to include per sub-query in deep-search mode.
    /// </summary>
    public int MaxSourcesPerSubQuery { get; init; } = 5;
}
