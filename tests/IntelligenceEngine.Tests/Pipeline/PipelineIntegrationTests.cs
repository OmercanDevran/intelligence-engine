using System.Net;
using System.Net.Http;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Registry;
using IntelligenceEngine.Pipeline;
using IntelligenceEngine.Slices.Bypass;
using IntelligenceEngine.Slices.Enrich;
using IntelligenceEngine.Slices.Extract;
using IntelligenceEngine.Slices.Fetch;
using IntelligenceEngine.Slices.Intent;
using IntelligenceEngine.Slices.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace IntelligenceEngine.Tests.Pipeline;

/// <summary>
/// End-to-end integration tests for the pipeline orchestration layer.
/// </summary>
public class PipelineIntegrationTests
{
    // ── Mock HTTP handler ─────────────────────────────────────────────────────

    private sealed class MockHttpMessageHandler : HttpMessageHandler
    {
        private readonly string _html;
        private readonly HttpStatusCode _statusCode;

        public MockHttpMessageHandler(
            string html = "<html><body>Mocked content</body></html>",
            HttpStatusCode statusCode = HttpStatusCode.OK)
        {
            _html = html;
            _statusCode = statusCode;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(_statusCode)
            {
                Content = new StringContent(_html),
                RequestMessage = request
            };
            return Task.FromResult(response);
        }
    }

    private sealed class MockHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpClient _client;

        public MockHttpClientFactory(HttpClient client)
        {
            _client = client;
        }

        public HttpClient CreateClient(string name) => _client;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static SliceRegistry BuildRegistry()
    {
        var registry = new SliceRegistry();
        registry.ScanAssembly(typeof(KeywordIntentSlice).Assembly);
        return registry;
    }

    private static IServiceProvider BuildServiceProvider(HttpClient? httpClient = null)
    {
        var services = new ServiceCollection();

        // Http
        var client = httpClient ?? new HttpClient(new MockHttpMessageHandler());
        var clientFactory = new MockHttpClientFactory(client);
        services.AddSingleton<IHttpClientFactory>(clientFactory);
        services.AddSingleton(client);

        // EF Core InMemory database for InMemoryStoreSlice
        services.AddDbContext<AssetDbContext>(options =>
            options.UseInMemoryDatabase(Guid.NewGuid().ToString()));

        // Add pipeline infrastructure
        services.AddIntelligencePipeline();

        return services.BuildServiceProvider();
    }

    // ── Tests ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Pipeline_RunAsync_ReturnsNonNullAsset()
    {
        // Arrange
        var registry = BuildRegistry();
        var sp = BuildServiceProvider();
        var builder = new PipelineBuilder(registry, sp);

        var config = new EngineConfig
        {
            Pipeline = ["intent", "fetch", "bypass", "extract", "enrich", "store"],
            IntentProvider = "keyword",
            FetchProvider = "http-direct",
            BypassProvider = "none",
            ExtractProvider = "llm-stub",
            EnrichProvider = "tmdb-stub",
            StoreProvider = "inmemory"
        };

        var pipeline = builder.Build(config);

        // Act
        var asset = await pipeline.RunAsync("The Matrix movie");

        // Assert
        Assert.NotNull(asset);
    }

    [Fact]
    public async Task Pipeline_RunAsync_SetsAssetTypeFromIntentSlice()
    {
        // Arrange
        var registry = BuildRegistry();
        var sp = BuildServiceProvider();
        var builder = new PipelineBuilder(registry, sp);

        var config = new EngineConfig
        {
            Pipeline = ["intent", "fetch", "bypass", "extract", "enrich", "store"],
            IntentProvider = "keyword",
            FetchProvider = "http-direct",
            BypassProvider = "none",
            ExtractProvider = "llm-stub",
            EnrichProvider = "tmdb-stub",
            StoreProvider = "inmemory"
        };

        var pipeline = builder.Build(config);

        // Act
        var asset = await pipeline.RunAsync("The Matrix movie");

        // Assert
        Assert.NotNull(asset);
        Assert.Equal("movie", asset.AssetType);
    }

    [Fact]
    public async Task Pipeline_RunAsync_WithBookQuery_SetsBookAssetType()
    {
        // Arrange
        var registry = BuildRegistry();
        var sp = BuildServiceProvider();
        var builder = new PipelineBuilder(registry, sp);

        var config = new EngineConfig
        {
            Pipeline = ["intent", "fetch", "bypass", "extract", "enrich", "store"],
            IntentProvider = "keyword",
            FetchProvider = "http-direct",
            BypassProvider = "none",
            ExtractProvider = "llm-stub",
            EnrichProvider = "tmdb-stub",
            StoreProvider = "inmemory"
        };

        var pipeline = builder.Build(config);

        // Act
        var asset = await pipeline.RunAsync("Harry Potter book");

        // Assert
        Assert.NotNull(asset);
        Assert.Equal("book", asset.AssetType);
    }

    [Fact]
    public void PipelineBuilder_Build_SwapBypassProvider_UsesFlareSolverrSlice()
    {
        // Arrange — verify that swapping bypass provider from 'none' to 'flaresolverr'
        // causes the registry to resolve FlareSolverrBypassSlice instead of NoneBypassSlice.
        var registry = BuildRegistry();

        // 'none' resolves to NoneBypassSlice
        var noneType = registry.Resolve("none");
        Assert.Equal(typeof(NoneBypassSlice), noneType);

        // 'flaresolverr' resolves to FlareSolverrBypassSlice
        var flareSolverrType = registry.Resolve("flaresolverr");
        Assert.Equal(typeof(FlareSolverrBypassSlice), flareSolverrType);
    }

    [Fact]
    public async Task Pipeline_RunAsync_IntentOnly_ReturnsAssetWithAssetType()
    {
        // Arrange — run only the intent stage
        var registry = BuildRegistry();
        var sp = BuildServiceProvider();
        var builder = new PipelineBuilder(registry, sp);

        var config = new EngineConfig
        {
            Pipeline = ["intent"],
            IntentProvider = "keyword",
            FetchProvider = "http-direct",
            BypassProvider = "none",
            ExtractProvider = "llm-stub",
            EnrichProvider = "tmdb-stub",
            StoreProvider = "inmemory"
        };

        var pipeline = builder.Build(config);

        // Act
        var asset = await pipeline.RunAsync("Breaking Bad series");

        // Assert
        Assert.NotNull(asset);
        Assert.Equal("series", asset.AssetType);
    }

    [Fact]
    public void AddIntelligencePipeline_RegistersRequiredServices()
    {
        // Arrange
        var services = new ServiceCollection();

        // Add a mock HTTP client factory
        services.AddSingleton<IHttpClientFactory>(
            new MockHttpClientFactory(new HttpClient(new MockHttpMessageHandler())));

        // Act
        services.AddIntelligencePipeline();
        var sp = services.BuildServiceProvider();

        // Assert — ISliceRegistry and IPipelineBuilder are registered
        var registry = sp.GetService<ISliceRegistry>();
        var pipelineBuilder = sp.GetService<IPipelineBuilder>();

        Assert.NotNull(registry);
        Assert.NotNull(pipelineBuilder);
    }

    [Fact]
    public void AddIntelligencePipeline_SliceRegistry_ContainsKnownProviders()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddSingleton<IHttpClientFactory>(
            new MockHttpClientFactory(new HttpClient(new MockHttpMessageHandler())));
        services.AddIntelligencePipeline();
        var sp = services.BuildServiceProvider();

        // Act
        var registry = sp.GetRequiredService<ISliceRegistry>();

        // Assert known slice providers are registered
        Assert.NotNull(registry.Resolve("keyword"));
        Assert.NotNull(registry.Resolve("http-direct"));
        Assert.NotNull(registry.Resolve("none"));
        Assert.NotNull(registry.Resolve("flaresolverr"));
        Assert.NotNull(registry.Resolve("captcha"));
        Assert.NotNull(registry.Resolve("llm-stub"));
        Assert.NotNull(registry.Resolve("tmdb-stub"));
        Assert.NotNull(registry.Resolve("inmemory"));
        Assert.NotNull(registry.Resolve("searxng"));
    }

    [Fact]
    public async Task Pipeline_FullRun_AssetHasEnrichmentsFromTmdbStub()
    {
        // Arrange
        var registry = BuildRegistry();
        var sp = BuildServiceProvider();
        var builder = new PipelineBuilder(registry, sp);

        var config = new EngineConfig
        {
            Pipeline = ["intent", "fetch", "bypass", "extract", "enrich", "store"],
            IntentProvider = "keyword",
            FetchProvider = "http-direct",
            BypassProvider = "none",
            ExtractProvider = "llm-stub",
            EnrichProvider = "tmdb-stub",
            StoreProvider = "inmemory"
        };

        var pipeline = builder.Build(config);

        // Act
        var asset = await pipeline.RunAsync("Inception film");

        // Assert
        Assert.NotNull(asset);
        Assert.Equal("movie", asset.AssetType);
        Assert.NotNull(asset.Enrichments);
        Assert.True(asset.Enrichments.RootElement.TryGetProperty("title", out _),
            "Enrichments should contain a 'title' field from TMDB stub");
    }

    // ── BFS tests ─────────────────────────────────────────────────────────────

    /// <summary>
    /// A mock HTTP handler that maps specific URLs to HTML responses.
    /// Unrecognised URLs return a minimal page with no links.
    /// </summary>
    private sealed class UrlRoutingHttpMessageHandler : HttpMessageHandler
    {
        private readonly Dictionary<string, string> _routes;
        private readonly string _defaultHtml;

        public UrlRoutingHttpMessageHandler(
            Dictionary<string, string> routes,
            string defaultHtml = "<html><body>no links</body></html>")
        {
            _routes = routes;
            _defaultHtml = defaultHtml;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var url = request.RequestUri?.ToString() ?? string.Empty;
            var html = _routes.TryGetValue(url, out var page) ? page : _defaultHtml;
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(html),
                RequestMessage = request
            };
            return Task.FromResult(response);
        }
    }

    [Fact]
    public async Task Pipeline_BFS_MaxDepth1_SourcesContainSeedAndLinkedUrls()
    {
        // Arrange — seed page links to two child URLs.
        // The defaultHtml (returned for any unrecognised URL including the google search)
        // contains links to two child pages.
        const string childUrl1 = "https://example.com/page1";
        const string childUrl2 = "https://example.com/page2";

        var seedHtml = $@"<html><body>Seed
            <a href=""{childUrl1}"">Page 1</a>
            <a href=""{childUrl2}"">Page 2</a>
        </body></html>";

        // child pages have no outbound links
        var routes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [childUrl1] = "<html><body>child1</body></html>",
            [childUrl2] = "<html><body>child2</body></html>"
        };

        // seedHtml is the default — returned for any URL not explicitly in routes
        var handler = new UrlRoutingHttpMessageHandler(routes, defaultHtml: seedHtml);
        var httpClient = new HttpClient(handler);
        var sp = BuildServiceProvider(httpClient);
        var registry = BuildRegistry();
        var builder = new PipelineBuilder(registry, sp);

        var config = new EngineConfig
        {
            Pipeline = ["intent", "fetch", "bypass", "extract"],
            IntentProvider = "keyword",
            FetchProvider = "http-direct",
            BypassProvider = "none",
            ExtractProvider = "llm-stub",
            EnrichProvider = "tmdb-stub",
            StoreProvider = "inmemory",
            Crawl = new CrawlConfig
            {
                MaxDepth = 1,
                MaxUrlsPerDepth = 10,
                MaxTotalUrls = 20
            }
        };

        var pipeline = builder.Build(config);

        // Act
        var asset = await pipeline.RunAsync("The Matrix movie");

        // Assert — Sources should contain the seed + 2 child URLs
        Assert.NotNull(asset.Sources);
        Assert.True(asset.Sources.Count >= 2, $"Expected at least 2 sources, got {asset.Sources.Count}");

        var sourceUrls = asset.Sources.Select(s => s.SourceUrl).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Contains(childUrl1, sourceUrls);
        Assert.Contains(childUrl2, sourceUrls);
    }

    [Fact]
    public async Task Pipeline_BFS_MaxUrlsPerDepth_CapsLinksPerLevel()
    {
        // Arrange — seed links to 5 children; MaxUrlsPerDepth=2 → only 2 fetched.
        // The seed HTML is returned as defaultHtml for any unrecognised URL (google search etc.)
        var links = Enumerable.Range(1, 5)
            .Select(i => $"https://example.com/page{i}")
            .ToArray();

        var hrefs = string.Concat(links.Select(u => $@"<a href=""{u}"">link</a>"));
        var seedHtml = $"<html><body>{hrefs}</body></html>";

        var routes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var l in links)
            routes[l] = "<html><body>child</body></html>";

        var handler = new UrlRoutingHttpMessageHandler(routes, defaultHtml: seedHtml);
        var httpClient = new HttpClient(handler);
        var sp = BuildServiceProvider(httpClient);
        var registry = BuildRegistry();
        var builder = new PipelineBuilder(registry, sp);

        var config = new EngineConfig
        {
            Pipeline = ["fetch", "bypass", "extract"],
            IntentProvider = "keyword",
            FetchProvider = "http-direct",
            BypassProvider = "none",
            ExtractProvider = "llm-stub",
            EnrichProvider = "tmdb-stub",
            StoreProvider = "inmemory",
            Crawl = new CrawlConfig
            {
                MaxDepth = 1,
                MaxUrlsPerDepth = 2,
                MaxTotalUrls = 100
            }
        };

        var pipeline = builder.Build(config);

        // Act
        var asset = await pipeline.RunAsync("The Matrix movie");

        // Assert — seed + 2 BFS children = 3 total sources
        Assert.NotNull(asset.Sources);
        Assert.Equal(3, asset.Sources.Count);
    }

    [Fact]
    public async Task Pipeline_BFS_MaxTotalUrls_HardCap()
    {
        // Arrange — seed links to 10 children; MaxTotalUrls=4 → seed + 3 BFS.
        // seedHtml is returned as the default for any unrecognised URL (google search etc.)
        var links = Enumerable.Range(1, 10)
            .Select(i => $"https://example.com/page{i}")
            .ToArray();

        var hrefs = string.Concat(links.Select(u => $@"<a href=""{u}"">link</a>"));
        var seedHtml = $"<html><body>{hrefs}</body></html>";

        var routes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var l in links)
            routes[l] = "<html><body>child</body></html>";

        var handler = new UrlRoutingHttpMessageHandler(routes, defaultHtml: seedHtml);
        var httpClient = new HttpClient(handler);
        var sp = BuildServiceProvider(httpClient);
        var registry = BuildRegistry();
        var builder = new PipelineBuilder(registry, sp);

        var config = new EngineConfig
        {
            Pipeline = ["fetch", "bypass", "extract"],
            IntentProvider = "keyword",
            FetchProvider = "http-direct",
            BypassProvider = "none",
            ExtractProvider = "llm-stub",
            EnrichProvider = "tmdb-stub",
            StoreProvider = "inmemory",
            Crawl = new CrawlConfig
            {
                MaxDepth = 1,
                MaxUrlsPerDepth = 100,
                MaxTotalUrls = 4
            }
        };

        var pipeline = builder.Build(config);

        // Act
        var asset = await pipeline.RunAsync("The Matrix movie");

        // Assert — hard cap of 4 total (seed counts as 1, so 3 BFS children)
        Assert.NotNull(asset.Sources);
        Assert.Equal(4, asset.Sources.Count);
    }

    [Fact]
    public async Task Pipeline_BFS_FollowDomains_FiltersOffDomainUrls()
    {
        // Arrange — seed page has links to both allowed and disallowed domains.
        // seedHtml is returned as the default for any unrecognised URL (google search etc.)
        const string allowedUrl = "https://allowed.com/page1";
        const string blockedUrl = "https://blocked.com/page2";

        var seedHtml = $@"<html><body>
            <a href=""{allowedUrl}"">allowed</a>
            <a href=""{blockedUrl}"">blocked</a>
        </body></html>";

        var routes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [allowedUrl] = "<html><body>allowed content</body></html>",
            [blockedUrl] = "<html><body>blocked content</body></html>"
        };

        var handler = new UrlRoutingHttpMessageHandler(routes, defaultHtml: seedHtml);
        var httpClient = new HttpClient(handler);
        var sp = BuildServiceProvider(httpClient);
        var registry = BuildRegistry();
        var builder = new PipelineBuilder(registry, sp);

        var config = new EngineConfig
        {
            Pipeline = ["fetch", "bypass", "extract"],
            IntentProvider = "keyword",
            FetchProvider = "http-direct",
            BypassProvider = "none",
            ExtractProvider = "llm-stub",
            EnrichProvider = "tmdb-stub",
            StoreProvider = "inmemory",
            Crawl = new CrawlConfig
            {
                MaxDepth = 1,
                MaxUrlsPerDepth = 10,
                MaxTotalUrls = 20,
                FollowDomains = ["allowed.com"]
            }
        };

        var pipeline = builder.Build(config);

        // Act
        var asset = await pipeline.RunAsync("The Matrix movie");

        // Assert — only seed + allowedUrl in sources; blocked.com filtered out
        Assert.NotNull(asset.Sources);
        var sourceUrls = asset.Sources.Select(s => s.SourceUrl).ToList();
        Assert.Contains(allowedUrl, sourceUrls);
        Assert.DoesNotContain(blockedUrl, sourceUrls);
    }

    [Fact]
    public async Task Pipeline_BFS_MaxDepth0_SourcesIsEmpty()
    {
        // Arrange — MaxDepth=0 means no BFS; Sources should remain empty
        var sp = BuildServiceProvider();
        var registry = BuildRegistry();
        var builder = new PipelineBuilder(registry, sp);

        var config = new EngineConfig
        {
            Pipeline = ["intent", "fetch", "bypass", "extract", "enrich", "store"],
            IntentProvider = "keyword",
            FetchProvider = "http-direct",
            BypassProvider = "none",
            ExtractProvider = "llm-stub",
            EnrichProvider = "tmdb-stub",
            StoreProvider = "inmemory"
            // Crawl defaults to MaxDepth=0
        };

        var pipeline = builder.Build(config);

        // Act
        var asset = await pipeline.RunAsync("The Matrix movie");

        // Assert — no BFS, so Sources is empty
        Assert.NotNull(asset);
        Assert.Empty(asset.Sources);
    }

    // ── Required BFS tests (card #1119) ──────────────────────────────────────

    [Fact]
    public async Task Pipeline_BFS_MaxDepth0_Sources_IsEmpty()
    {
        // Arrange — MaxDepth=0 means no BFS at all; even with links in HTML,
        // Asset.Sources must be empty.
        const string childUrl1 = "https://example.com/link1";
        const string childUrl2 = "https://example.com/link2";

        var htmlWithLinks = $@"<html><body>
            <a href=""{childUrl1}"">link1</a>
            <a href=""{childUrl2}"">link2</a>
        </body></html>";

        var handler = new MockHttpMessageHandler(htmlWithLinks);
        var httpClient = new HttpClient(handler);
        var sp = BuildServiceProvider(httpClient);
        var registry = BuildRegistry();
        var builder = new PipelineBuilder(registry, sp);

        var config = new EngineConfig
        {
            Pipeline = ["intent", "fetch", "bypass", "extract", "enrich", "store"],
            IntentProvider = "keyword",
            FetchProvider = "http-direct",
            BypassProvider = "none",
            ExtractProvider = "llm-stub",
            EnrichProvider = "tmdb-stub",
            StoreProvider = "inmemory",
            Crawl = new CrawlConfig
            {
                MaxDepth = 0   // explicitly zero — no crawl
            }
        };

        var pipeline = builder.Build(config);

        // Act
        var asset = await pipeline.RunAsync("The Matrix movie");

        // Assert — no BFS, so Sources is empty
        Assert.NotNull(asset);
        Assert.Empty(asset.Sources);
    }

    [Fact]
    public async Task Pipeline_BFS_MaxDepth1_Sources_ContainsCrawledUrls()
    {
        // Arrange — seed page links to 2 absolute child URLs; MaxDepth=1 should
        // crawl both and add them to Asset.Sources.
        const string childUrl1 = "https://example.com/crawled1";
        const string childUrl2 = "https://example.com/crawled2";

        var seedHtml = $@"<html><body>Seed page
            <a href=""{childUrl1}"">Page 1</a>
            <a href=""{childUrl2}"">Page 2</a>
        </body></html>";

        var routes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [childUrl1] = "<html><body>child1</body></html>",
            [childUrl2] = "<html><body>child2</body></html>"
        };

        // seedHtml returned for any URL not explicitly in routes (incl. seed)
        var handler = new UrlRoutingHttpMessageHandler(routes, defaultHtml: seedHtml);
        var httpClient = new HttpClient(handler);
        var sp = BuildServiceProvider(httpClient);
        var registry = BuildRegistry();
        var builder = new PipelineBuilder(registry, sp);

        var config = new EngineConfig
        {
            Pipeline = ["intent", "fetch", "bypass", "extract"],
            IntentProvider = "keyword",
            FetchProvider = "http-direct",
            BypassProvider = "none",
            ExtractProvider = "llm-stub",
            EnrichProvider = "tmdb-stub",
            StoreProvider = "inmemory",
            Crawl = new CrawlConfig
            {
                MaxDepth = 1,
                MaxUrlsPerDepth = 10,
                MaxTotalUrls = 20
            }
        };

        var pipeline = builder.Build(config);

        // Act
        var asset = await pipeline.RunAsync("The Matrix movie");

        // Assert — Sources should contain SourceRecord entries for both child URLs
        Assert.NotNull(asset.Sources);
        Assert.True(asset.Sources.Count >= 2,
            $"Expected at least 2 sources, got {asset.Sources.Count}");

        var sourceUrls = asset.Sources.Select(s => s.SourceUrl)
                                      .ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Contains(childUrl1, sourceUrls);
        Assert.Contains(childUrl2, sourceUrls);
    }

    [Fact]
    public async Task Pipeline_BFS_MaxUrlsPerDepth_CapsDiscoveredUrls()
    {
        // Arrange — seed links to 3 children; MaxUrlsPerDepth=1 → only 1 extra
        // URL should appear in Sources.
        const string childUrl1 = "https://example.com/cap1";
        const string childUrl2 = "https://example.com/cap2";
        const string childUrl3 = "https://example.com/cap3";

        var seedHtml = $@"<html><body>
            <a href=""{childUrl1}"">link1</a>
            <a href=""{childUrl2}"">link2</a>
            <a href=""{childUrl3}"">link3</a>
        </body></html>";

        var routes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [childUrl1] = "<html><body>child1</body></html>",
            [childUrl2] = "<html><body>child2</body></html>",
            [childUrl3] = "<html><body>child3</body></html>"
        };

        var handler = new UrlRoutingHttpMessageHandler(routes, defaultHtml: seedHtml);
        var httpClient = new HttpClient(handler);
        var sp = BuildServiceProvider(httpClient);
        var registry = BuildRegistry();
        var builder = new PipelineBuilder(registry, sp);

        var config = new EngineConfig
        {
            Pipeline = ["fetch", "bypass", "extract"],
            IntentProvider = "keyword",
            FetchProvider = "http-direct",
            BypassProvider = "none",
            ExtractProvider = "llm-stub",
            EnrichProvider = "tmdb-stub",
            StoreProvider = "inmemory",
            Crawl = new CrawlConfig
            {
                MaxDepth = 1,
                MaxUrlsPerDepth = 1,   // cap at 1 discovered URL per level
                MaxTotalUrls = 100
            }
        };

        var pipeline = builder.Build(config);

        // Act
        var asset = await pipeline.RunAsync("The Matrix movie");

        // Assert — seed (1) + 1 capped BFS child = 2 total sources
        Assert.NotNull(asset.Sources);
        Assert.Equal(2, asset.Sources.Count);
    }

    [Fact]
    public async Task Pipeline_BFS_FollowDomains_FiltersOffDomainLinks()
    {
        // Arrange — seed page has links to both allowed.com and blocked.com;
        // only allowed.com should appear in Sources.
        const string allowedUrl = "https://allowed.com/page1";
        const string blockedUrl = "https://blocked.com/page2";

        var seedHtml = $@"<html><body>
            <a href=""{allowedUrl}"">allowed</a>
            <a href=""{blockedUrl}"">blocked</a>
        </body></html>";

        var routes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [allowedUrl] = "<html><body>allowed content</body></html>",
            [blockedUrl] = "<html><body>blocked content</body></html>"
        };

        var handler = new UrlRoutingHttpMessageHandler(routes, defaultHtml: seedHtml);
        var httpClient = new HttpClient(handler);
        var sp = BuildServiceProvider(httpClient);
        var registry = BuildRegistry();
        var builder = new PipelineBuilder(registry, sp);

        var config = new EngineConfig
        {
            Pipeline = ["fetch", "bypass", "extract"],
            IntentProvider = "keyword",
            FetchProvider = "http-direct",
            BypassProvider = "none",
            ExtractProvider = "llm-stub",
            EnrichProvider = "tmdb-stub",
            StoreProvider = "inmemory",
            Crawl = new CrawlConfig
            {
                MaxDepth = 1,
                MaxUrlsPerDepth = 10,
                MaxTotalUrls = 20,
                FollowDomains = ["allowed.com"]
            }
        };

        var pipeline = builder.Build(config);

        // Act
        var asset = await pipeline.RunAsync("The Matrix movie");

        // Assert — allowed.com URL present; blocked.com URL absent
        Assert.NotNull(asset.Sources);
        var sourceUrls = asset.Sources.Select(s => s.SourceUrl).ToList();
        Assert.Contains(allowedUrl, sourceUrls);
        Assert.DoesNotContain(blockedUrl, sourceUrls);
    }
}
