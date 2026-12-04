using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Registry;

namespace IntelligenceEngine.Slices.Fetch;

/// <summary>
/// Fetches search results from a SearXNG instance and returns the aggregated JSON
/// response as the <see cref="FetchResult.Html"/> field for downstream processing.
/// </summary>
[SlicePlugin("searxng", DisplayName = "SearXNG Search Fetch")]
public sealed class SearXngFetchSlice : IFetchSlice
{
    private readonly HttpClient _httpClient;
    private readonly SearXngConfig _config;

    public SearXngFetchSlice(HttpClient httpClient, SearXngConfig config)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    public async Task<FetchResult> ExecuteAsync(
        FetchSliceConfig input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.Url);

        var query = Uri.EscapeDataString(input.Url);
        var categories = Uri.EscapeDataString(_config.Categories);
        var language = Uri.EscapeDataString(_config.Language);
        var format = Uri.EscapeDataString(_config.Format);

        var requestUrl = $"{_config.BaseUrl.TrimEnd('/')}/search" +
                         $"?q={query}" +
                         $"&format={format}" +
                         $"&categories={categories}" +
                         $"&language={language}" +
                         (!string.IsNullOrWhiteSpace(_config.Engines)
                             ? $"&engines={Uri.EscapeDataString(_config.Engines)}"
                             : string.Empty) +
                         (_config.SafeSearch.HasValue ? $"&safesearch={_config.SafeSearch.Value}" : string.Empty);

        using var response = await _httpClient.GetAsync(requestUrl, cancellationToken);

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        var statusCode = (int)response.StatusCode;

        return new FetchResult(json, requestUrl, statusCode);
    }
}
