using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Interfaces;
using IntelligenceEngine.Core.Models;
using IntelligenceEngine.Core.Registry;
using IntelligenceEngine.Pipeline;
using IntelligenceEngine.Slices.Extract;
using IntelligenceEngine.Slices.Fetch;
using IntelligenceEngine.Slices.Intent;
using IntelligenceEngine.Slices.Store;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace IntelligenceEngine.Tests.Api;

public sealed class CrawlerRegressionTests
{
    private sealed class CapturingHttpHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, string?, HttpResponseMessage> _responder;
        public List<string> CapturedBodies { get; } = [];

        public CapturingHttpHandler(Func<HttpRequestMessage, string?, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string? body = request.Content is not null
                ? await request.Content.ReadAsStringAsync(cancellationToken)
                : null;
            if (body is not null)
                CapturedBodies.Add(body);
            return _responder(request, body);
        }
    }

    private sealed class FixedHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpClient _client;
        public FixedHttpClientFactory(HttpClient client) => _client = client;
        public HttpClient CreateClient(string name) => _client;
    }

    private sealed class ApiTestFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
        }
    }

    [Fact]
    public async Task Api_Health_And_Crawl_Then_ListAssets_ReturnsCrawledAsset()
    {
        await using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();

        var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        var crawlResponse = await client.PostAsJsonAsync("/crawl", new { query = "The Matrix movie" });
        Assert.Equal(HttpStatusCode.OK, crawlResponse.StatusCode);

        var crawled = await crawlResponse.Content.ReadFromJsonAsync<Asset>();
        Assert.NotNull(crawled);
        Assert.Equal("movie", crawled.AssetType);
        Assert.False(string.IsNullOrWhiteSpace(crawled.Title));

        var listResponse = await client.GetAsync("/assets");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var assets = await listResponse.Content.ReadFromJsonAsync<List<Asset>>();
        Assert.NotNull(assets);
        Assert.Contains(assets, a => a.Id == crawled.Id && a.AssetType == "movie");

        var filteredResponse = await client.GetAsync("/assets?type=movie&query=matrix");
        Assert.Equal(HttpStatusCode.OK, filteredResponse.StatusCode);
        var filtered = await filteredResponse.Content.ReadFromJsonAsync<List<Asset>>();
        Assert.NotNull(filtered);
        Assert.Contains(filtered, a => a.Id == crawled.Id);
    }

    [Fact]
    public async Task SqliteStore_PersistsAssetTypeMediaLinks_AndHandlesRepeatUpsertWithNewGuid()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AssetDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new AssetDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var repo = new EfAssetRepository(db);
        var first = new Asset
        {
            Provider = "pipeline",
            ExternalId = "same query",
            AssetType = "movie",
            Title = "Initial Title",
            Description = "First pass",
            Media = [new AssetMedia { MediaType = "image", Url = "https://example.com/poster.jpg", SortOrder = 0 }],
            Links = [new AssetLink { Rel = "source", Href = "https://example.com/info", Label = "Info" }]
        };

        var saved1 = await repo.UpsertAsync(first);
        // Calling UpsertAsync again with exact same entity instance (mirrors CrawlEndpoint after Store slice)
        var saved1Again = await repo.UpsertAsync(saved1);
        Assert.Equal(saved1.Id, saved1Again.Id);

        // Re-crawl same query generates a new Guid ID but same (Provider, ExternalId)
        var second = new Asset
        {
            Id = Guid.NewGuid(),
            Provider = "pipeline",
            ExternalId = "same query",
            AssetType = "series",
            Title = "Updated Title",
            Description = "Second pass",
            Media = [new AssetMedia { MediaType = "image", Url = "https://example.com/poster2.jpg", SortOrder = 0 }],
            Links = [new AssetLink { Rel = "source", Href = "https://example.com/info2", Label = "Info 2" }]
        };

        var saved2 = await repo.UpsertAsync(second);
        Assert.Equal(saved1.Id, saved2.Id);
        Assert.Equal("series", saved2.AssetType);
        Assert.Equal("Updated Title", saved2.Title);
        Assert.Single(saved2.Media);
        Assert.Single(saved2.Links);

        var all = await repo.ListByProviderAsync(string.Empty);
        Assert.Single(all);
        Assert.Equal("series", all[0].AssetType);

        var byType = await repo.ListByProviderAsync("series");
        Assert.Single(byType);
    }

    [Fact]
    public async Task LlmSlices_SendStreamFalse_AndPipelineExtractsSearXngMediaAndLinks()
    {
        var searxngPayload = JsonSerializer.Serialize(new
        {
            query = "Inception 2010",
            results = new[]
            {
                new
                {
                    title = "Inception (2010) - Wikipedia",
                    url = "https://en.wikipedia.org/wiki/Inception",
                    content = "Inception is a 2010 science fiction action film written and directed by Christopher Nolan.",
                    img_src = "https://upload.wikimedia.org/inception.jpg"
                },
                new
                {
                    title = "Inception - IMDb",
                    url = "https://www.imdb.com/title/tt1375666/",
                    content = "A thief who steals corporate secrets through dream-sharing technology.",
                    img_src = ""
                }
            }
        });

        var handler = new CapturingHttpHandler((req, _) =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("/search"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(searxngPayload, Encoding.UTF8, "application/json")
                };
            }

            // Simulate intent then extract responses
            var isIntent = req.Content is not null &&
                           req.Content.ReadAsStringAsync().GetAwaiter().GetResult().Contains("assetType");

            var llmJson = isIntent
                ? "{\"assetType\": \"general\", \"canonicalQuery\": \"Inception 2010\"}"
                : JsonSerializer.Serialize(new
                {
                    title = "Inception",
                    summary = "A 2010 sci-fi thriller directed by Christopher Nolan.",
                    year = 2010,
                    type = "movie",
                    imageUrl = "https://example.com/inception-hero.jpg",
                    tags = new[] { "sci-fi", "nolan" },
                    facts = new { Director = "Christopher Nolan", Year = "2010" },
                    confidence = 0.95
                });

            var completion = JsonSerializer.Serialize(new
            {
                choices = new[] { new { message = new { role = "assistant", content = llmJson } } }
            });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(completion, Encoding.UTF8, "application/json")
            };
        });

        var httpClient = new HttpClient(handler);
        var services = new ServiceCollection();
        services.AddSingleton<IHttpClientFactory>(new FixedHttpClientFactory(httpClient));
        services.AddSingleton(httpClient);
        services.AddSingleton(new LlmConfig
        {
            BaseUrl = "http://llm.local/v1",
            ApiKey = "test-key",
            Model = "test-model",
            AllowGenerated = false
        });
        services.AddSingleton(new SearXngConfig
        {
            BaseUrl = "http://searxng.local",
            Format = "json",
            Categories = "general",
            Language = "auto"
        });
        services.AddDbContext<AssetDbContext>(o => o.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        services.AddIntelligencePipeline();

        await using var sp = services.BuildServiceProvider();
        var builder = sp.GetRequiredService<IPipelineBuilder>();
        var config = new EngineConfig
        {
            Pipeline = ["intent", "fetch", "bypass", "extract", "enrich", "store"],
            IntentProvider = "llm",
            FetchProvider = "searxng",
            BypassProvider = "none",
            ExtractProvider = "llm",
            EnrichProvider = "tmdb-stub",
            StoreProvider = "inmemory"
        };

        var pipeline = builder.Build(config);
        var asset = await pipeline.RunAsync("Inception 2010");

        Assert.Equal("Inception", asset.Title);
        Assert.Equal("movie", asset.AssetType);
        Assert.Empty(asset.Sources); // MaxDepth == 0 contract preserved
        Assert.Equal(2, asset.Media.Count);
        Assert.Equal("https://example.com/inception-hero.jpg", asset.Media[0].Url);
        Assert.Equal(2, asset.Links.Count);
        Assert.Contains(asset.Links, l => l.Href == "https://en.wikipedia.org/wiki/Inception");

        // Verify every OpenAI completion payload explicitly disabled streaming
        Assert.Equal(2, handler.CapturedBodies.Count);
        Assert.All(handler.CapturedBodies, body =>
        {
            using var doc = JsonDocument.Parse(body);
            Assert.True(doc.RootElement.TryGetProperty("stream", out var streamProp));
            Assert.False(streamProp.GetBoolean());
        });
    }

    [Fact]
    public async Task SearXngFetchSlice_IncludesSafeSearchParam_WhenConfigured_AndCrawlNsfwSetsAdultAssetType()
    {
        string? capturedSearchUrl = null;
        var searxHandler = new CapturingHttpHandler((req, _) =>
        {
            capturedSearchUrl = req.RequestUri!.ToString();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"results\":[]}", Encoding.UTF8, "application/json")
            };
        });

        using var http = new HttpClient(searxHandler);
        var slice = new SearXngFetchSlice(http, new SearXngConfig
        {
            BaseUrl = "http://searxng.local",
            Format = "json",
            Categories = "general",
            Language = "auto",
            SafeSearch = 0
        });
        await slice.ExecuteAsync(new FetchSliceConfig("adult studio scene"));
        Assert.NotNull(capturedSearchUrl);
        Assert.Contains("safesearch=0", capturedSearchUrl);

        await using var factory = new ApiTestFactory();
        using var apiClient = factory.CreateClient();
        var crawlRes = await apiClient.PostAsJsonAsync("/crawl", new { query = "Studio Archive Entry", nsfw = true });
        Assert.Equal(HttpStatusCode.OK, crawlRes.StatusCode);

        var asset = await crawlRes.Content.ReadFromJsonAsync<Asset>();
        Assert.NotNull(asset);
        Assert.Equal("adult", asset.AssetType);

        var adultList = await apiClient.GetFromJsonAsync<List<Asset>>("/assets?type=adult");
        Assert.NotNull(adultList);
        Assert.Contains(adultList, a => a.Id == asset.Id && a.AssetType == "adult");
    }
}
