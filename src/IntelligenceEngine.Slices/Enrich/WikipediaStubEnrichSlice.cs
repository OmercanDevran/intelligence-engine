using System.Text.Json;
using IntelligenceEngine.Core.Models;
using IntelligenceEngine.Core.Registry;

namespace IntelligenceEngine.Slices.Enrich;

/// <summary>
/// Stub Wikipedia enrich slice. Returns fake summary and wikidataUrl as a
/// <see cref="JsonDocument"/> without making any real network calls.
/// Accepts an <see cref="IHttpClientFactory"/> so real HTTP can be swapped in later.
/// </summary>
[SlicePlugin("wikipedia-stub", DisplayName = "Wikipedia Stub Enrich")]
public sealed class WikipediaStubEnrichSlice : IEnrichSlice
{
    private readonly IHttpClientFactory _httpClientFactory;

    public string Provider => "wikipedia-stub";

    public WikipediaStubEnrichSlice(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
    }

    public Task<EnrichResult> ExecuteAsync(Asset input, CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            summary = "This is a stub Wikipedia summary for the asset.",
            wikidataUrl = "https://www.wikidata.org/wiki/Q00000000"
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
