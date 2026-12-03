namespace IntelligenceEngine.Core.Config;

/// <summary>
/// Configuration for the deep-think iterative reasoning pipeline mode.
/// </summary>
public sealed class DeepThinkConfig
{
    /// <summary>Maximum number of reasoning iterations before forcing synthesis.</summary>
    public int MaxIterations { get; init; } = 3;

    /// <summary>Confidence score (0.0–1.0) at which the loop exits early.</summary>
    public double ConfidenceThreshold { get; init; } = 0.85;
}
