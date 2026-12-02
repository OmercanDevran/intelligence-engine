namespace IntelligenceEngine.Slices.Fetch;

/// <summary>
/// The result of a fetch operation containing the raw HTML, the final response URL, and the HTTP status code.
/// </summary>
public sealed record FetchResult(
    string Html,
    string ResponseUrl,
    int StatusCode);
