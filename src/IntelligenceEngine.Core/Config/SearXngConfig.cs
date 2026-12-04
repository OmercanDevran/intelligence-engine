namespace IntelligenceEngine.Core.Config;

/// <summary>
/// Configuration for the SearXNG search provider.
/// </summary>
public sealed class SearXngConfig
{
    /// <summary>Base URL of the SearXNG instance (e.g. "http://localhost:8080").</summary>
    public string BaseUrl { get; init; } = "http://localhost:8080";

    /// <summary>Response format requested from SearXNG.</summary>
    public string Format { get; init; } = "json";

    /// <summary>Comma-separated list of search categories (e.g. "general").</summary>
    public string Categories { get; init; } = "general";

    /// <summary>Search language code (e.g. "auto", "en", "de").</summary>
    public string Language { get; init; } = "auto";

    /// <summary>Optional SearXNG safe search level (0 = none, 1 = moderate, 2 = strict).</summary>
    public int? SafeSearch { get; init; }

    /// <summary>Optional comma-separated list of SearXNG engines (e.g. "bing,yahoo,yandex,wikipedia").</summary>
    public string Engines { get; init; } = string.Empty;
}
