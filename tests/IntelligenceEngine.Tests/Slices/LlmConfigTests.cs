using System.Net;
using System.Text;
using System.Text.Json;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Slices.Extract;
using IntelligenceEngine.Slices.Intent;
using Xunit;

namespace IntelligenceEngine.Tests.Slices;

/// <summary>
/// Tests that verify <see cref="LlmConfig.AllowGenerated"/> defaults and
/// its effect on the outgoing system prompt sent to the LLM endpoint.
/// </summary>
public class LlmConfigTests
{
    // ── LlmConfig defaults ────────────────────────────────────────────────────

    [Fact]
    public void LlmConfig_AllowGenerated_DefaultsToFalse()
    {
        var config = new LlmConfig();
        Assert.False(config.AllowGenerated);
    }

    [Fact]
    public void LlmConfig_AllowGenerated_CanBeSetToTrue()
    {
        var config = new LlmConfig { AllowGenerated = true };
        Assert.True(config.AllowGenerated);
    }

    // ── LlmExtractSlice system-prompt behaviour ───────────────────────────────

    [Fact]
    public async Task LlmExtractSlice_AllowGeneratedFalse_IncludesNoFabricationInstruction()
    {
        string? capturedBody = null;

        var handler = new MockHttpMessageHandler(async request =>
        {
            capturedBody = await request.Content!.ReadAsStringAsync();
            return CreateFakeCompletionResponse("""{"title":"test","summary":"s","year":null,"type":"general","tags":[],"facts":{},"confidence":0.9}""");
        });

        var config = new LlmConfig { AllowGenerated = false };
        var slice = BuildExtractSlice(handler, config);

        await slice.ExecuteAsync("some markdown content");

        Assert.NotNull(capturedBody);
        // The no-fabrication instruction should appear in the system message content
        Assert.Contains("Do NOT generate", capturedBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task LlmExtractSlice_AllowGeneratedTrue_OmitsNoFabricationInstruction()
    {
        string? capturedBody = null;

        var handler = new MockHttpMessageHandler(async request =>
        {
            capturedBody = await request.Content!.ReadAsStringAsync();
            return CreateFakeCompletionResponse("""{"title":"test","summary":"s","year":null,"type":"general","tags":[],"facts":{},"confidence":0.9}""");
        });

        var config = new LlmConfig { AllowGenerated = true };
        var slice = BuildExtractSlice(handler, config);

        await slice.ExecuteAsync("some markdown content");

        Assert.NotNull(capturedBody);
        Assert.DoesNotContain("Do NOT generate", capturedBody, StringComparison.OrdinalIgnoreCase);
    }

    // ── LlmIntentSlice system-prompt behaviour ────────────────────────────────

    [Fact]
    public async Task LlmIntentSlice_AllowGeneratedFalse_IncludesNoFabricationInstruction()
    {
        string? capturedBody = null;

        var handler = new MockHttpMessageHandler(async request =>
        {
            capturedBody = await request.Content!.ReadAsStringAsync();
            return CreateFakeCompletionResponse("""{"assetType":"movie","canonicalQuery":"The Matrix (1999)"}""");
        });

        var config = new LlmConfig { AllowGenerated = false };
        var slice = BuildIntentSlice(handler, config);

        await slice.ExecuteAsync("Matrix movie");

        Assert.NotNull(capturedBody);
        Assert.Contains("Do NOT generate", capturedBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task LlmIntentSlice_AllowGeneratedTrue_OmitsNoFabricationInstruction()
    {
        string? capturedBody = null;

        var handler = new MockHttpMessageHandler(async request =>
        {
            capturedBody = await request.Content!.ReadAsStringAsync();
            return CreateFakeCompletionResponse("""{"assetType":"movie","canonicalQuery":"The Matrix (1999)"}""");
        });

        var config = new LlmConfig { AllowGenerated = true };
        var slice = BuildIntentSlice(handler, config);

        await slice.ExecuteAsync("Matrix movie");

        Assert.NotNull(capturedBody);
        Assert.DoesNotContain("Do NOT generate", capturedBody, StringComparison.OrdinalIgnoreCase);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static LlmExtractSlice BuildExtractSlice(HttpMessageHandler handler, LlmConfig config)
    {
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://localhost") };
        var factory = new SingleClientHttpClientFactory(httpClient);
        return new LlmExtractSlice(factory, config);
    }

    private static LlmIntentSlice BuildIntentSlice(HttpMessageHandler handler, LlmConfig config)
    {
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://localhost") };
        var factory = new SingleClientHttpClientFactory(httpClient);
        return new LlmIntentSlice(factory, config);
    }

    /// <summary>Wraps a plain JSON string as a minimal OpenAI chat completion response.</summary>
    private static HttpResponseMessage CreateFakeCompletionResponse(string contentJson)
    {
        // Escape the inner JSON so it embeds cleanly as a JSON string value
        var escaped = JsonEncodedText.Encode(contentJson).ToString();
        var body = $$"""
            {
                "choices": [
                    {
                        "message": {
                            "role": "assistant",
                            "content": "{{escaped}}"
                        }
                    }
                ]
            }
            """;

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
    }

    // ── Inner helpers ─────────────────────────────────────────────────────────

    /// <summary>
    /// Minimal <see cref="IHttpClientFactory"/> that always returns the same pre-configured client.
    /// </summary>
    private sealed class SingleClientHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpClient _client;
        public SingleClientHttpClientFactory(HttpClient client) => _client = client;
        public HttpClient CreateClient(string name) => _client;
    }

    /// <summary>
    /// <see cref="HttpMessageHandler"/> that delegates to a user-supplied async function,
    /// making it easy to capture request details and return mock responses.
    /// </summary>
    private sealed class MockHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _handler;

        public MockHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
            => _handler = handler;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => _handler(request);
    }
}
