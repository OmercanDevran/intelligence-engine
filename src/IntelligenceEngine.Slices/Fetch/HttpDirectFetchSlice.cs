using IntelligenceEngine.Core.Registry;

namespace IntelligenceEngine.Slices.Fetch;

/// <summary>
/// Fetches raw HTML content via a standard <see cref="HttpClient"/> (direct HTTP request).
/// </summary>
[SlicePlugin("http-direct", DisplayName = "HTTP Direct Fetch")]
public sealed class HttpDirectFetchSlice : IFetchSlice
{
    private readonly HttpClient _httpClient;

    public HttpDirectFetchSlice(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    public async Task<FetchResult> ExecuteAsync(
        FetchSliceConfig input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.Url);

        using var response = await _httpClient.GetAsync(input.Url, cancellationToken);

        var html = await response.Content.ReadAsStringAsync(cancellationToken);
        var responseUrl = response.RequestMessage?.RequestUri?.ToString() ?? input.Url;
        var statusCode = (int)response.StatusCode;

        return new FetchResult(html, responseUrl, statusCode);
    }
}
