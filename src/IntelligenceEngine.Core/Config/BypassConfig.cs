namespace IntelligenceEngine.Core.Config;

/// <summary>
/// Controls which pipeline stages can be bypassed (skipped) for development or testing.
/// </summary>
public sealed class BypassConfig
{
    /// <summary>Skip the download stage entirely; use cached/stubbed data.</summary>
    public bool Download { get; init; }

    /// <summary>Skip the enrichment/AI stage.</summary>
    public bool Enrichment { get; init; }

    /// <summary>Skip persisting results to the store.</summary>
    public bool Store { get; init; }
}
