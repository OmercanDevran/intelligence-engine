namespace IntelligenceEngine.Core.Config;

/// <summary>
/// Configuration for BFS web crawling behaviour.
/// </summary>
public sealed class CrawlConfig
{
    /// <summary>
    /// Maximum BFS depth to crawl from the seed URL.
    /// 0 = no crawling (default, preserves existing behaviour).
    /// </summary>
    public int MaxDepth { get; init; } = 0;

    /// <summary>
    /// Maximum number of URLs fetched at each BFS depth level.
    /// </summary>
    public int MaxUrlsPerDepth { get; init; } = 5;

    /// <summary>
    /// Hard cap on the total number of URLs visited across all depths.
    /// </summary>
    public int MaxTotalUrls { get; init; } = 20;

    /// <summary>
    /// Allowlist of domains the crawler may follow.
    /// An empty array means any domain is allowed.
    /// </summary>
    public string[] FollowDomains { get; init; } = [];
}
