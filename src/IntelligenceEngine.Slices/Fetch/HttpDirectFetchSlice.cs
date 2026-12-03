using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Registry;

namespace IntelligenceEngine.Slices.Fetch;

/// <summary>
/// Fetches raw HTML content via a standard <see cref="HttpClient"/> (direct HTTP request).
/// Rotates through the configured User-Agent strings on each request.
/// </summary>
[SlicePlugin("http-direct", DisplayName = "HTTP Direct Fetch")]
public sealed class HttpDirectFetchSlice : IFetchSlice
{
    private readonly HttpClient _httpClient;
    private readonly FetchConfig _fetchConfig;
    private int _uaIndex;

    public HttpDirectFetchSlice(HttpClient httpClient, FetchConfig? fetchConfig = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _fetchConfig = fetchConfig ?? new FetchConfig();
    }

    public async Task<FetchResult> ExecuteAsync(
        FetchSliceConfig input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.Url);

        var normalizedUrl = UrlNormalizer.Normalize(input.Url);
        using var request = new HttpRequestMessage(HttpMethod.Get, normalizedUrl);

        // Rotate User-Agent if list is non-empty
        if (_fetchConfig.UserAgents is { Length: > 0 } uas)
        {
            var index = Interlocked.Increment(ref _uaIndex);
            var ua = uas[(index - 1) % uas.Length];
            request.Headers.TryAddWithoutValidation("User-Agent", ua);
        }

        using var response = await _httpClient.SendAsync(request, cancellationToken);

        var html = await response.Content.ReadAsStringAsync(cancellationToken);
        var responseUrl = UrlNormalizer.Normalize(response.RequestMessage?.RequestUri?.ToString() ?? input.Url);
        var statusCode = (int)response.StatusCode;

        return new FetchResult(html, responseUrl, statusCode);
    }
}
