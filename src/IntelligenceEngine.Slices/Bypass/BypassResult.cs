using IntelligenceEngine.Slices.Fetch;

namespace IntelligenceEngine.Slices.Bypass;

/// <summary>
/// The result of a bypass operation containing the processed HTML, the final response URL, and the HTTP status code.
/// </summary>
public sealed record BypassResult(
    string Html,
    string ResponseUrl,
    int StatusCode)
{
    /// <summary>
    /// Creates a <see cref="BypassResult"/> from an existing <see cref="FetchResult"/>.
    /// </summary>
    public static BypassResult FromFetchResult(FetchResult fetchResult)
        => new(fetchResult.Html, fetchResult.ResponseUrl, fetchResult.StatusCode);
}
