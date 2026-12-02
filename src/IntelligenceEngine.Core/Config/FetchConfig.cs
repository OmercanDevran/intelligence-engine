namespace IntelligenceEngine.Core.Config;

/// <summary>
/// Configuration for HTTP fetch behaviour: User-Agent rotation, request delay jitter,
/// and per-domain rate limiting.
/// </summary>
public sealed class FetchConfig
{
    /// <summary>
    /// List of User-Agent strings to rotate through on each outgoing request.
    /// When empty no User-Agent header is set.
    /// </summary>
    public string[] UserAgents { get; init; } = [];

    /// <summary>
    /// Minimum delay in milliseconds between BFS fetch requests.
    /// </summary>
    public int MinDelayMs { get; init; } = 0;

    /// <summary>
    /// Maximum delay in milliseconds between BFS fetch requests.
    /// </summary>
    public int MaxDelayMs { get; init; } = 0;

    /// <summary>
    /// Per-domain rate limit in milliseconds (minimum gap between requests to the same domain).
    /// </summary>
    public int PerDomainRateLimitMs { get; init; } = 0;
}
