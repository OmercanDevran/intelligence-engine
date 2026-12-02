using System.Net.Http.Json;
using System.Text.Json;
using IntelligenceEngine.Core.Registry;
using IntelligenceEngine.Slices.Fetch;

namespace IntelligenceEngine.Slices.Bypass;

/// <summary>
/// Bypass slice that routes requests through FlareSolverr to circumvent bot-detection.
/// Posts to the FlareSolverr HTTP API and parses the response.
/// </summary>
[SlicePlugin("flaresolverr", DisplayName = "FlareSolverr Bypass")]
public sealed class FlareSolverrBypassSlice : IBypassSlice
{
    private readonly IHttpClientFactory _httpClientFactory;

    public FlareSolverrBypassSlice(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
    }

    public async Task<BypassResult> ExecuteAsync(
        (BypassSliceConfig Config, FetchResult FetchResult) input,
        CancellationToken cancellationToken = default)
    {
        var (config, fetchResult) = input;

        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(fetchResult);
        ArgumentException.ThrowIfNullOrWhiteSpace(config.EndpointUrl);

        var client = _httpClientFactory.CreateClient("flaresolverr");

        var payload = new
        {
            cmd = "request.get",
            url = fetchResult.ResponseUrl,
            maxTimeout = 60000
        };

        using var response = await client.PostAsJsonAsync(config.EndpointUrl, payload, cancellationToken);
        response.EnsureSuccessStatusCode();

        using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        var root = document.RootElement;

        var html = root
            .GetProperty("solution")
            .GetProperty("response")
            .GetString() ?? string.Empty;

        var responseUrl = root
            .GetProperty("solution")
            .GetProperty("url")
            .GetString() ?? fetchResult.ResponseUrl;

        var statusCode = root
            .GetProperty("solution")
            .TryGetProperty("status", out var statusElem)
                ? statusElem.GetInt32()
                : 200;

        return new BypassResult(html, responseUrl, statusCode);
    }
}
