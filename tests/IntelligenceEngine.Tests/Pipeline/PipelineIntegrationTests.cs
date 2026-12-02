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
        Assert.NotNull(registry.Resolve("llm-stub"));
        Assert.NotNull(registry.Resolve("tmdb-stub"));
        Assert.NotNull(registry.Resolve("inmemory"));
        Assert.NotNull(registry.Resolve("searxng"));
    }

    [Fact]
    public void SliceRegistry_ScanAssembly_SearXngProviderIsDiscoverable()
    {
        // Arrange
        var registry = BuildRegistry();

        // Act
        var sliceType = registry.Resolve("searxng");

        // Assert — the SearXNG fetch slice should be discoverable after ScanAssembly
        Assert.NotNull(sliceType);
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
}
