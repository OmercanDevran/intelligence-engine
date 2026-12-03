namespace IntelligenceEngine.Core.Config;

/// <summary>
/// Configuration for the Playwright headless Chromium fetch provider.
/// </summary>
public sealed record PlaywrightConfig
{
    /// <summary>Navigation timeout in milliseconds.</summary>
    public int TimeoutMs { get; init; } = 30000;

    /// <summary>Whether to run the browser in headless mode.</summary>
    public bool Headless { get; init; } = true;
}
