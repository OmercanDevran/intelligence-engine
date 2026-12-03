using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Slices.Fetch;
using Xunit;

namespace IntelligenceEngine.Tests.Slices;

public class DeepThinkSliceTests
{
    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns responses in sequential order; falls back to empty 200 when exhausted.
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
                Content = new StringContent("{\"choices\":[{\"message\":{\"role\":\"assistant\",\"content\":\"synthesized answer\"}}]}")
            });
        }
    }

    /// <summary>
    /// Routes clients: LLM client vs SearXNG client based on name suffix.
    /// </summary>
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
            if (name.EndsWith("_searxng"))
                return _searxngClient;
            return _llmClient;
        }
    }

    /// <summary>
    /// Builds a mock LLM response for a reasoning step with the given confidence.
    /// </summary>
    private static HttpResponseMessage MakeReasoningResponse(double confidence, string[] gaps = null!)
    {
        var gapsJson = gaps is { Length: > 0 }
            ? "[" + string.Join(",", gaps.Select(g => $"\"{g}\"")) + "]"
            : "[]";
        // The content is the LLM-returned JSON for a reasoning result
        var innerJson = $"{{\\\"answer\\\": \\\"some reasoning\\\", \\\"gaps\\\": {gapsJson.Replace("\"", "\\\"")}, \\\"confidence\\\": {confidence.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}";
        var body = $"{{\"choices\":[{{\"message\":{{\"role\":\"assistant\",\"content\":\"{innerJson}\"}}}}]}}";
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
        };
    }

    /// <summary>
    /// Builds a mock LLM response for the synthesis step.
    /// </summary>
    private static HttpResponseMessage MakeSynthesisResponse(string text = "final synthesized answer")
    {
        var body = $"{{\"choices\":[{{\"message\":{{\"role\":\"assistant\",\"content\":\"{text}\"}}}}]}}";
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
        };
    }

    private static HttpResponseMessage MakeSearXngResponse()
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"results\":[]}")
        };
    }

    private static DeepThinkSlice CreateSlice(
        IHttpClientFactory factory,
        DeepThinkConfig? config = null)
    {
        return new DeepThinkSlice(
            factory,
            new LlmConfig { BaseUrl = "http://llm.local", Model = "test-model" },
            new SearXngConfig { BaseUrl = "http://searxng.local", Format = "json", Categories = "general", Language = "auto" },
            config ?? new DeepThinkConfig());
    }

    // ── Tests ─────────────────────────────────────────────────────────────────

    [Fact]
    public void DeepThinkConfig_Defaults()
    {
        var config = new DeepThinkConfig();

        Assert.Equal(3, config.MaxIterations);
        Assert.Equal(0.85, config.ConfidenceThreshold);
    }

    [Fact]
    public async Task DeepThink_EarlyExit_WhenConfidenceThresholdMet()
    {
        // Arrange: first reasoning response has confidence >= 0.85, so only 1 iteration runs
        // LLM calls: 1 reasoning call + 1 synthesis call = 2 total
        var llmHandler = new SequentialMockHttpMessageHandler(
        [
            MakeReasoningResponse(0.90),  // iteration 1 — high confidence, early exit
            MakeSynthesisResponse()       // synthesis call
        ]);
        var searxngHandler = new SequentialMockHttpMessageHandler([]);

        var factory = new MultiClientFactory(
            new HttpClient(llmHandler),
            new HttpClient(searxngHandler));

        var slice = CreateSlice(factory, new DeepThinkConfig { MaxIterations = 3, ConfidenceThreshold = 0.85 });

        // Act
        var result = await slice.ExecuteAsync("test query");

        // Assert
        Assert.NotNull(result);
        Assert.Equal(200, result.StatusCode);

        var doc = JsonDocument.Parse(result.Html);
        Assert.True(doc.RootElement.TryGetProperty("iterations", out var iterElem));
        // Should have exited after 1 iteration
        Assert.Equal(1, iterElem.GetInt32());

        Assert.True(doc.RootElement.TryGetProperty("confidence", out var confElem));
        Assert.True(confElem.GetDouble() >= 0.85);
    }

    [Fact]
    public async Task DeepThink_RunsMultipleIterations_WhenConfidenceLow()
    {
        // Arrange: first two responses have low confidence, third has confidence >= 0.85
        // LLM calls: 3 reasoning + 1 synthesis = 4 total (gaps from iterations 1 & 2 trigger SearXNG fetches)
        var llmHandler = new SequentialMockHttpMessageHandler(
        [
            MakeReasoningResponse(0.4, ["gap about topic A"]),   // iteration 1 — low
            MakeReasoningResponse(0.6, ["gap about topic B"]),   // iteration 2 — low
            MakeReasoningResponse(0.90),                         // iteration 3 — high, exit
            MakeSynthesisResponse()                              // synthesis
        ]);
        var searxngHandler = new SequentialMockHttpMessageHandler(
        [
            MakeSearXngResponse(),  // gap 1
            MakeSearXngResponse()   // gap 2
        ]);

        var factory = new MultiClientFactory(
            new HttpClient(llmHandler),
            new HttpClient(searxngHandler));

        var slice = CreateSlice(factory, new DeepThinkConfig { MaxIterations = 3, ConfidenceThreshold = 0.85 });

        // Act
        var result = await slice.ExecuteAsync("test query");

        // Assert
        Assert.NotNull(result);
        var doc = JsonDocument.Parse(result.Html);
        Assert.True(doc.RootElement.TryGetProperty("iterations", out var iterElem));
        // Should have run 3 iterations
        Assert.Equal(3, iterElem.GetInt32());
    }

    [Fact]
    public async Task DeepThink_ReachesMaxIterations()
    {
        // Arrange: all reasoning responses have very low confidence (0.1), so MaxIterations is reached
        var llmHandler = new SequentialMockHttpMessageHandler(
        [
            MakeReasoningResponse(0.1, ["gap 1"]),  // iteration 1
            MakeReasoningResponse(0.1, ["gap 2"]),  // iteration 2
            MakeReasoningResponse(0.1, ["gap 3"]),  // iteration 3
            MakeSynthesisResponse()                 // synthesis — always called
        ]);
        var searxngHandler = new SequentialMockHttpMessageHandler(
        [
            MakeSearXngResponse(),
            MakeSearXngResponse(),
            MakeSearXngResponse()
        ]);

        var factory = new MultiClientFactory(
            new HttpClient(llmHandler),
            new HttpClient(searxngHandler));

        var slice = CreateSlice(factory, new DeepThinkConfig { MaxIterations = 3, ConfidenceThreshold = 0.85 });

        // Act
        var result = await slice.ExecuteAsync("test query");

        // Assert
        Assert.NotNull(result);
        Assert.Equal(200, result.StatusCode);

        var doc = JsonDocument.Parse(result.Html);
        Assert.True(doc.RootElement.TryGetProperty("iterations", out var iterElem));
        // Should have run exactly MaxIterations (3)
        Assert.Equal(3, iterElem.GetInt32());

        // Result should still be a valid FetchResult
        Assert.NotNull(result.Html);
        Assert.Contains("deep-think:", result.ResponseUrl);
    }
}
