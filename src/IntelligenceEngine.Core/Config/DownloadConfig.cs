namespace IntelligenceEngine.Core.Config;

/// <summary>
/// Configuration for the HTTP download stage.
/// </summary>
public sealed class DownloadConfig
{
    /// <summary>Maximum number of concurrent HTTP requests per pipeline run.</summary>
    public int MaxConcurrency { get; init; } = 4;

    /// <summary>Timeout for a single HTTP request.</summary>
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Number of retry attempts on transient failures.</summary>
    public int RetryCount { get; init; } = 3;

    /// <summary>Base delay between retries (exponential back-off is applied).</summary>
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(2);
}
