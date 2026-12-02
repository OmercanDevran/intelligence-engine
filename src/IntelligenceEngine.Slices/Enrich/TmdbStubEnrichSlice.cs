using System.Text.Json;
using IntelligenceEngine.Core.Models;
using IntelligenceEngine.Core.Registry;

namespace IntelligenceEngine.Slices.Enrich;

/// <summary>
/// Stub TMDB enrich slice. Returns fake movie data (title, year, posterUrl) as a
/// <see cref="JsonDocument"/> without making any real network calls.
/// Accepts an <see cref="IHttpClientFactory"/> so real HTTP can be swapped in later.
/// </summary>
[SlicePlugin("tmdb-stub", DisplayName = "TMDB Stub Enrich")]
public sealed class TmdbStubEnrichSlice : IEnrichSlice
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly TmdbEnrichConfig _config;

    public string Provider => "tmdb-stub";

    public TmdbStubEnrichSlice(IHttpClientFactory httpClientFactory, TmdbEnrichConfig? config = null)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _config = config ?? new TmdbEnrichConfig();
    }

    public Task<EnrichResult> ExecuteAsync(Asset input, CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            title = "Stub Movie Title",
            year = 2024,
            posterUrl = "https://image.tmdb.org/t/p/stub/poster.jpg"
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
