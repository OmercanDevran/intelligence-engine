using System.Text.Json;
using IntelligenceEngine.Core.Models;
using IntelligenceEngine.Core.Registry;

namespace IntelligenceEngine.Slices.Enrich;

/// <summary>
/// Stub Yahoo Finance enrich slice. Returns fake stock ticker and price as a
/// <see cref="JsonDocument"/> without making any real network calls.
/// Accepts an <see cref="IHttpClientFactory"/> so real HTTP can be swapped in later.
/// </summary>
[SlicePlugin("yahoofin-stub", DisplayName = "Yahoo Finance Stub Enrich")]
public sealed class YahooFinanceStubEnrichSlice : IEnrichSlice
{
    private readonly IHttpClientFactory _httpClientFactory;

    public string Provider => "yahoofin-stub";

    public YahooFinanceStubEnrichSlice(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
    }

    public Task<EnrichResult> ExecuteAsync(Asset input, CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            ticker = "STUB",
            price = 42.00m
        };

        var data = JsonDocument.Parse(JsonSerializer.Serialize(payload));

        var result = new EnrichResult
        {
            AssetId = input.Id,
            Provider = Provider,
            Data = data
        };

        return Task.FromResult(result);
    }
}
