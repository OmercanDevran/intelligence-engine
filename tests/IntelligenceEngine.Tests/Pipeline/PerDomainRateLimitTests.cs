using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Models;
using IntelligenceEngine.Pipeline;
using IntelligenceEngine.Slices.Bypass;
using IntelligenceEngine.Slices.Enrich;
using IntelligenceEngine.Slices.Extract;
using IntelligenceEngine.Slices.Fetch;
using IntelligenceEngine.Slices.Intent;
using IntelligenceEngine.Slices.Store;
using Moq;
using Xunit;

namespace IntelligenceEngine.Tests.Pipeline;

/// <summary>
/// Verifies that the BFS loop enforces <see cref="FetchConfig.PerDomainRateLimitMs"/>
/// between consecutive fetches to the same domain.
/// </summary>
public class PerDomainRateLimitTests
{
    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Seed HTML containing two links to the same domain (example.com/page2 and example.com/page3).
    /// BFS will try to fetch both.
    /// </summary>
    private const string SeedHtml =
        "<html><body>" +
        @"<a href=""https://example.com/page2"">link2</a> " +
        @"<a href=""https://example.com/page3"">link3</a>" +
        "</body></html>";

    private const string Page2Html = "<html><body>page 2</body></html>";
    private const string Page3Html = "<html><body>page 3</body></html>";

    // ── Pipeline factory ──────────────────────────────────────────────────────

    /// <summary>
    /// Builds a minimal <see cref="Pipeline"/> with the given configs, using
    /// a recording <paramref name="fetchSlice"/> and no-op mocks for other stages.
    /// </summary>
    private static IntelligenceEngine.Pipeline.Pipeline BuildPipeline(
        IFetchSlice fetchSlice,
        FetchConfig fetchConfig,
        CrawlConfig crawlConfig)
    {
        // Intent: returns a known asset type
        var intentMock = new Mock<IIntentSlice>();
        intentMock
            .Setup(s => s.ExecuteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new IntentResult("unknown", "query"));

        // Bypass: pass-through
        var bypassMock = new Mock<IBypassSlice>();
        bypassMock
            .Setup(s => s.ExecuteAsync(It.IsAny<(BypassSliceConfig, FetchResult)>(), It.IsAny<CancellationToken>()))
            .Returns<(BypassSliceConfig, FetchResult), CancellationToken>(
                (input, _) => Task.FromResult(BypassResult.FromFetchResult(input.Item2)));

        // Extract: returns empty JSON
        var extractMock = new Mock<IExtractSlice>();
        extractMock
            .Setup(s => s.ExecuteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExtractResult { Data = JsonDocument.Parse("{}") });

        // Enrich: no-op
        var enrichMock = new Mock<IEnrichSlice>();
        enrichMock
            .Setup(s => s.ExecuteAsync(It.IsAny<Asset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EnrichResult());

        // Store: returns asset unchanged
        var storeMock = new Mock<IStoreSlice>();
        storeMock
            .Setup(s => s.ExecuteAsync(It.IsAny<Asset>(), It.IsAny<CancellationToken>()))
            .Returns<Asset, CancellationToken>((a, _) => Task.FromResult(new StoreResult { Asset = a }));

        var engineConfig = new EngineConfig
        {
            Pipeline = ["fetch"],
            FetchProvider = "http-direct",
            BypassProvider = "none",
            ExtractProvider = "llm-stub",
            EnrichProvider = "tmdb-stub",
            StoreProvider = "inmemory"
        };

        return new IntelligenceEngine.Pipeline.Pipeline(
            engineConfig,
            crawlConfig,
            fetchConfig,
            intentMock.Object,
            fetchSlice,
            bypassMock.Object,
            extractMock.Object,
            enrichMock.Object,
            storeMock.Object);
    }

    // ── Tests ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task BfsFetch_SameDomain_IsDelayedByPerDomainRateLimitMs()
    {
        // Arrange
        // The pipeline's "fetch" stage calls fetchSlice with a google-search URL.
        // Its HTML response (SeedHtml) contains two links on example.com.
        // BFS then fetches /page2 and /page3 — both are on example.com, so the
        // second BFS fetch must be delayed by at least PerDomainRateLimitMs.
        const int rateLimitMs = 150;

        // Record the timestamp each time the BFS fetches a page
        var bfsFetchTimes = new List<DateTimeOffset>();

        var fetchMock = new Mock<IFetchSlice>();

        // Initial "fetch" stage call — returns seed HTML regardless of the URL built by the pipeline
        fetchMock
            .Setup(s => s.ExecuteAsync(
                It.Is<FetchSliceConfig>(c => !c.Url.Contains("example.com")),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FetchResult(SeedHtml, "https://example.com/seed", 200));

        // BFS fetch of /page2
        fetchMock
            .Setup(s => s.ExecuteAsync(
                It.Is<FetchSliceConfig>(c => c.Url == "https://example.com/page2"),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                bfsFetchTimes.Add(DateTimeOffset.UtcNow);
                return new FetchResult(Page2Html, "https://example.com/page2", 200);
            });

        // BFS fetch of /page3
        fetchMock
            .Setup(s => s.ExecuteAsync(
                It.Is<FetchSliceConfig>(c => c.Url == "https://example.com/page3"),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                bfsFetchTimes.Add(DateTimeOffset.UtcNow);
                return new FetchResult(Page3Html, "https://example.com/page3", 200);
            });

        var fetchConfig = new FetchConfig { PerDomainRateLimitMs = rateLimitMs };
        var crawlConfig = new CrawlConfig
        {
            MaxDepth = 1,
            MaxUrlsPerDepth = 5,
            MaxTotalUrls = 10,
            FollowDomains = [] // allow any domain
        };

        var pipeline = BuildPipeline(fetchMock.Object, fetchConfig, crawlConfig);

        // Act
        await pipeline.RunAsync("query");

        // Assert — BFS should have fetched both pages
        Assert.True(bfsFetchTimes.Count >= 2,
            $"Expected at least 2 BFS fetch calls; got {bfsFetchTimes.Count}. " +
            "Ensure SeedHtml contains two links the BFS can follow.");

        // The gap between the two same-domain BFS fetches must be at least rateLimitMs
        // (allow 10 ms tolerance for scheduling jitter in CI)
        var gap = bfsFetchTimes[1] - bfsFetchTimes[0];
        Assert.True(gap.TotalMilliseconds >= rateLimitMs - 10,
            $"Expected gap >= {rateLimitMs} ms between same-domain BFS fetches; " +
            $"actual gap = {gap.TotalMilliseconds:F1} ms");
    }

    [Fact]
    public async Task BfsFetch_DifferentDomains_AreNotDelayed()
    {
        // Arrange — seed page links to two *different* domains;
        // no per-domain delay should be applied.
        const int rateLimitMs = 500; // large value: would be noticeable if applied

        const string crossDomainSeedHtml =
            "<html><body>" +
            @"<a href=""https://alpha.com/page"">alpha</a> " +
            @"<a href=""https://beta.com/page"">beta</a>" +
            "</body></html>";

        var fetchMock = new Mock<IFetchSlice>();

        // Initial fetch stage
        fetchMock
            .Setup(s => s.ExecuteAsync(
                It.Is<FetchSliceConfig>(c => !c.Url.Contains("alpha.com") && !c.Url.Contains("beta.com")),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FetchResult(crossDomainSeedHtml, "https://alpha.com/seed", 200));

        // BFS fetches for the two different domains
        fetchMock
            .Setup(s => s.ExecuteAsync(
                It.Is<FetchSliceConfig>(c => c.Url.Contains("alpha.com")),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FetchResult("<html>alpha</html>", "https://alpha.com/page", 200));

        fetchMock
            .Setup(s => s.ExecuteAsync(
                It.Is<FetchSliceConfig>(c => c.Url.Contains("beta.com")),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FetchResult("<html>beta</html>", "https://beta.com/page", 200));

        var fetchConfig = new FetchConfig { PerDomainRateLimitMs = rateLimitMs };
        var crawlConfig = new CrawlConfig
        {
            MaxDepth = 1,
            MaxUrlsPerDepth = 5,
            MaxTotalUrls = 10,
            FollowDomains = []
        };

        var pipeline = BuildPipeline(fetchMock.Object, fetchConfig, crawlConfig);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        await pipeline.RunAsync("query");
        sw.Stop();

        // The whole run should complete well under the rate limit because the
        // BFS fetches are to different domains (no delay imposed).
        Assert.True(sw.ElapsedMilliseconds < rateLimitMs,
            $"Pipeline took {sw.ElapsedMilliseconds} ms but should not have waited {rateLimitMs} ms " +
            "for fetches to different domains");
    }
}
