namespace IntelligenceEngine.Slices.Fetch;

/// <summary>
/// Configuration for a fetch slice, specifying the target URL and provider.
/// </summary>
public sealed record FetchSliceConfig(
    string Url,
    string Provider = "http-direct");
