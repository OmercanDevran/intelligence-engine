using System.Net.Http;
using System.Text.Json;
using IntelligenceEngine.Core.Models;
using IntelligenceEngine.Slices.Enrich;
using Xunit;

namespace IntelligenceEngine.Tests.Slices;

/// <summary>
/// Unit tests for the Enrich slice family (TMDB, Wikipedia, YahooFinance stubs).
/// No network calls are made — stubs return hard-coded fake data.
/// </summary>
public class EnrichSliceTests
{
    // ── helpers ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Minimal IHttpClientFactory stub that never creates real HTTP clients.
    /// </summary>
    private sealed class NoOpHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            throw new InvalidOperationException("No HTTP calls should be made in stub tests.");
    }

    private static Asset MakeAsset(string title = "Test Asset") =>
        new Asset { Title = title, Provider = "test", ExternalId = "ext-1" };

    // ── TmdbStubEnrichSlice ───────────────────────────────────────────────────

    [Fact]
    public async Task TmdbStub_Returns_Title_Year_PosterUrl()
    {
        var slice = new TmdbStubEnrichSlice(new NoOpHttpClientFactory());
        var asset = MakeAsset();

        var result = await slice.ExecuteAsync(asset);

        Assert.Equal("tmdb-stub", result.Provider);
        Assert.Equal(asset.Id, result.AssetId);

        var root = result.Data.RootElement;
        Assert.True(root.TryGetProperty("title", out var title), "Missing 'title' key");
        Assert.Equal(JsonValueKind.String, title.ValueKind);
        Assert.False(string.IsNullOrWhiteSpace(title.GetString()));

        Assert.True(root.TryGetProperty("year", out var year), "Missing 'year' key");
        Assert.Equal(JsonValueKind.Number, year.ValueKind);

        Assert.True(root.TryGetProperty("posterUrl", out var posterUrl), "Missing 'posterUrl' key");
        Assert.Equal(JsonValueKind.String, posterUrl.ValueKind);
        Assert.False(string.IsNullOrWhiteSpace(posterUrl.GetString()));
    }

    [Fact]
    public async Task TmdbStub_Provider_Name_Is_TmdbStub()
    {
        var slice = new TmdbStubEnrichSlice(new NoOpHttpClientFactory());
        Assert.Equal("tmdb-stub", slice.Provider);
    }

    [Fact]
    public async Task TmdbStub_Accepts_TmdbEnrichConfig_With_ApiKey()
    {
        var config = new TmdbEnrichConfig { ApiKey = "my-api-key", Provider = "tmdb-stub" };
        var slice = new TmdbStubEnrichSlice(new NoOpHttpClientFactory(), config);

        var result = await slice.ExecuteAsync(MakeAsset());

        Assert.NotNull(result);
    }

    // ── WikipediaStubEnrichSlice ──────────────────────────────────────────────

    [Fact]
    public async Task WikipediaStub_Returns_Summary_And_WikidataUrl()
    {
        var slice = new WikipediaStubEnrichSlice(new NoOpHttpClientFactory());
        var asset = MakeAsset();

        var result = await slice.ExecuteAsync(asset);

        Assert.Equal("wikipedia-stub", result.Provider);
        Assert.Equal(asset.Id, result.AssetId);

        var root = result.Data.RootElement;
        Assert.True(root.TryGetProperty("summary", out var summary), "Missing 'summary' key");
        Assert.Equal(JsonValueKind.String, summary.ValueKind);
        Assert.False(string.IsNullOrWhiteSpace(summary.GetString()));

        Assert.True(root.TryGetProperty("wikidataUrl", out var wikidataUrl), "Missing 'wikidataUrl' key");
        Assert.Equal(JsonValueKind.String, wikidataUrl.ValueKind);
        Assert.False(string.IsNullOrWhiteSpace(wikidataUrl.GetString()));
    }

    [Fact]
    public async Task WikipediaStub_Provider_Name_Is_WikipediaStub()
    {
        var slice = new WikipediaStubEnrichSlice(new NoOpHttpClientFactory());
        Assert.Equal("wikipedia-stub", slice.Provider);
    }

    // ── YahooFinanceStubEnrichSlice ───────────────────────────────────────────

    [Fact]
    public async Task YahooFinanceStub_Returns_Ticker_And_Price()
    {
        var slice = new YahooFinanceStubEnrichSlice(new NoOpHttpClientFactory());
        var asset = MakeAsset();

        var result = await slice.ExecuteAsync(asset);

        Assert.Equal("yahoofin-stub", result.Provider);
        Assert.Equal(asset.Id, result.AssetId);

        var root = result.Data.RootElement;
        Assert.True(root.TryGetProperty("ticker", out var ticker), "Missing 'ticker' key");
        Assert.Equal(JsonValueKind.String, ticker.ValueKind);
        Assert.False(string.IsNullOrWhiteSpace(ticker.GetString()));

        Assert.True(root.TryGetProperty("price", out var price), "Missing 'price' key");
        Assert.Equal(JsonValueKind.Number, price.ValueKind);
    }

    [Fact]
    public async Task YahooFinanceStub_Provider_Name_Is_YahoofinStub()
    {
        var slice = new YahooFinanceStubEnrichSlice(new NoOpHttpClientFactory());
        Assert.Equal("yahoofin-stub", slice.Provider);
    }

    // ── No network calls verification ────────────────────────────────────────

    [Fact]
    public async Task AllStubs_DoNotCallHttpClientFactory()
    {
        // The NoOpHttpClientFactory throws if CreateClient is called,
        // so if any of these awaits complete without throwing, no HTTP calls were made.
        var factory = new NoOpHttpClientFactory();
        var asset = MakeAsset();

        await new TmdbStubEnrichSlice(factory).ExecuteAsync(asset);
        await new WikipediaStubEnrichSlice(factory).ExecuteAsync(asset);
        await new YahooFinanceStubEnrichSlice(factory).ExecuteAsync(asset);
    }
}
