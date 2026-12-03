namespace IntelligenceEngine.Core.Config;

/// <summary>
/// Root configuration for the intelligence engine.
/// </summary>
public sealed class EngineConfig
{
    public const string SectionName = "IntelligenceEngine";

    /// <summary>
    /// Ordered list of pipeline stage names.
    /// Valid stage names: "intent", "fetch", "bypass", "extract", "enrich", "store".
    /// </summary>
    public string[] Pipeline { get; init; } = ["intent", "fetch", "bypass", "extract", "enrich", "store"];

    /// <summary>Provider name for the intent slice (e.g. "keyword", "openai-stub").</summary>
    public string IntentProvider { get; init; } = "keyword";

    /// <summary>Provider name for the fetch slice (e.g. "http-direct").</summary>
    public string FetchProvider { get; init; } = "http-direct";

    /// <summary>Provider name for the bypass slice (e.g. "none", "flaresolverr").</summary>
    public string BypassProvider { get; init; } = "none";

    /// <summary>Provider name for the captcha solver (e.g. "none", "2captcha", "anticaptcha").</summary>
    public string CaptchaProvider { get; init; } = "none";

    /// <summary>Provider name for the extract slice (e.g. "llm-stub", "html-to-markdown").</summary>
    public string ExtractProvider { get; init; } = "llm-stub";

    /// <summary>Provider name for the enrich slice (e.g. "tmdb-stub", "wikipedia-stub").</summary>
    public string EnrichProvider { get; init; } = "tmdb-stub";

    /// <summary>Provider name for the store slice (e.g. "inmemory", "sqlite").</summary>
    public string StoreProvider { get; init; } = "inmemory";

    public BypassConfig Bypass { get; init; } = new();
    public DownloadConfig Download { get; init; } = new();
    public StoreConfig Store { get; init; } = new();
    public LlmConfig Llm { get; init; } = new();
    public SearXngConfig SearXng { get; init; } = new();
    public CrawlConfig Crawl { get; init; } = new();
    public FetchConfig Fetch { get; init; } = new();
    public PlaywrightConfig Playwright { get; init; } = new();
    public SearchModeConfig SearchMode { get; init; } = new();
    public DeepThinkConfig DeepThink { get; init; } = new();
    public CaptchaConfig Captcha { get; init; } = new();
}
