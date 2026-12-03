using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Slices.Fetch;
using Xunit;

namespace IntelligenceEngine.Tests.Slices;

public class DeepSearchSliceTests
{
    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>
    /// A handler that returns different responses for each sequential request.
    /// </summary>
    private sealed class SequentialMockHttpMessageHandler : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses;

        public SequentialMockHttpMessageHandler(IEnumerable<HttpResponseMessage> responses)
        {
            _responses = new Queue<HttpResponseMessage>(responses);
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_responses.TryDequeue(out var response))
                return Task.FromResult(response);

            // Fallback: empty 200
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"results\":[]}")
            });
        }
    }

    private sealed class NamedClientFactory : IHttpClientFactory
    {
        private readonly HttpClient _client;

        public NamedClientFactory(HttpClient client) => _client = client;

        public HttpClient CreateClient(string name) => _client;
    }

    private sealed class MultiClientFactory : IHttpClientFactory
    {
        private readonly HttpClient _llmClient;
        private readonly HttpClient _searxngClient;

        public MultiClientFactory(HttpClient llmClient, HttpClient searxngClient)
        {
            _llmClient = llmClient;
            _searxngClient = searxngClient;
        }

        public HttpClient CreateClient(string name)
        {
            // The slice uses nameof(DeepSearchSlice) for LLM and nameof(DeepSearchSlice)+"_searxng" for SearXNG
            if (name.EndsWith("_searxng"))
                return _searxngClient;
            return _llmClient;
        }
    }

    private static string MakeLlmResponse(string[] subQueries)
    {
        var queriesJson = JsonSerializer.Serialize(subQueries);
        // Escape quotes in JSON for embedding in the content string
        var escapedJson = queriesJson.Replace("\"", "\\\"");
        return "{\"choices\":[{\"message\":{\"role\":\"assistant\",\"content\":\"" + escapedJson + "\"}}]}";
    }

    private static string MakeSearXngResponse(string[] urls)
    {
        var results = urls.Select(u => $"{{\"url\":\"{u}\",\"title\":\"Result for {u}\"}}");
        return $"{{\"results\":[{string.Join(",", results)}]}}";
    }

    // ── Tests ─────────────────────────────────────────────────────────────────

    [Fact]
    public void SearchModeConfig_Defaults()
    {
        var config = new SearchModeConfig();

        Assert.Equal("normal", config.Mode);
        Assert.Equal(3, config.SubQueryCount);
        Assert.Equal(5, config.MaxSourcesPerSubQuery);
    }

    [Fact]
    public async Task DeepSearch_AggregatesResults()
    {
        // Arrange
        // LLM returns 2 sub-queries
        var subQueries = new[] { "sub query 1", "sub query 2" };
        var llmResponseBody = MakeLlmResponse(subQueries);

        // SearXNG returns different result sets for each sub-query
        var searxng1Body = MakeSearXngResponse(["https://example.com/a", "https://example.com/b"]);
        var searxng2Body = MakeSearXngResponse(["https://example.com/c", "https://example.com/d"]);

        var llmHandler = new SequentialMockHttpMessageHandler(
        [
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(llmResponseBody, System.Text.Encoding.UTF8, "application/json")
            }
        ]);
        var searxngHandler = new SequentialMockHttpMessageHandler(
        [
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(searxng1Body)
            },
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(searxng2Body)
            }
        ]);

        var factory = new MultiClientFactory(
            new HttpClient(llmHandler),
            new HttpClient(searxngHandler));

        var searchModeConfig = new SearchModeConfig
        {
            Mode = "deep-search",
            SubQueryCount = 2,
            MaxSourcesPerSubQuery = 5
        };

        var slice = new DeepSearchSlice(
            factory,
            new LlmConfig { BaseUrl = "http://llm.local", Model = "test-model" },
            new SearXngConfig { BaseUrl = "http://searxng.local", Format = "json", Categories = "general", Language = "auto" },
            searchModeConfig);

        // Act
        var result = await slice.ExecuteAsync("test query");

        // Assert
        Assert.NotNull(result);
        Assert.Equal(200, result.StatusCode);

        // The Html field should contain merged JSON with results from both sub-queries
        var doc = JsonDocument.Parse(result.Html);
        Assert.True(doc.RootElement.TryGetProperty("results", out var resultsElem));
        Assert.Equal(JsonValueKind.Array, resultsElem.ValueKind);

        var urls = resultsElem.EnumerateArray()
            .Select(r => r.GetProperty("url").GetString())
            .ToList();

        // Should contain results from both fetches
        Assert.Contains("https://example.com/a", urls);
        Assert.Contains("https://example.com/b", urls);
        Assert.Contains("https://example.com/c", urls);
        Assert.Contains("https://example.com/d", urls);
    }

    [Fact]
    public async Task DeepSearch_DeduplicatesResultsByUrl()
    {
        // Arrange
        // LLM returns 2 sub-queries
        var subQueries = new[] { "sub query 1", "sub query 2" };
        var llmResponseBody = MakeLlmResponse(subQueries);

        // Both sub-queries return overlapping URLs
        const string sharedUrl = "https://example.com/shared";
        var searxng1Body = MakeSearXngResponse([sharedUrl, "https://example.com/unique1"]);
        var searxng2Body = MakeSearXngResponse([sharedUrl, "https://example.com/unique2"]);

        var llmHandler = new SequentialMockHttpMessageHandler(
        [
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(llmResponseBody, System.Text.Encoding.UTF8, "application/json")
            }
        ]);
        var searxngHandler = new SequentialMockHttpMessageHandler(
        [
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(searxng1Body)
            },
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(searxng2Body)
            }
        ]);

        var factory = new MultiClientFactory(
            new HttpClient(llmHandler),
            new HttpClient(searxngHandler));

        var searchModeConfig = new SearchModeConfig
        {
            Mode = "deep-search",
            SubQueryCount = 2,
            MaxSourcesPerSubQuery = 5
        };

        var slice = new DeepSearchSlice(
            factory,
            new LlmConfig { BaseUrl = "http://llm.local", Model = "test-model" },
            new SearXngConfig { BaseUrl = "http://searxng.local", Format = "json", Categories = "general", Language = "auto" },
            searchModeConfig);

        // Act
        var result = await slice.ExecuteAsync("test query");

        // Assert
        Assert.NotNull(result);
        var doc = JsonDocument.Parse(result.Html);
        Assert.True(doc.RootElement.TryGetProperty("results", out var resultsElem));

        var urls = resultsElem.EnumerateArray()
            .Select(r => r.GetProperty("url").GetString())
            .ToList();

        // The shared URL should appear only once
        var sharedCount = urls.Count(u => u == sharedUrl);
        Assert.Equal(1, sharedCount);

        // Both unique URLs should be present
        Assert.Contains("https://example.com/unique1", urls);
        Assert.Contains("https://example.com/unique2", urls);

        // Total should be 3 (shared + unique1 + unique2), not 4
        Assert.Equal(3, urls.Count);
    }
}
