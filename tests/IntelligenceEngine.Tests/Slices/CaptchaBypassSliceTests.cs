using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Slices.Bypass;
using IntelligenceEngine.Slices.Fetch;
using Xunit;

namespace IntelligenceEngine.Tests.Slices;

public class CaptchaBypassSliceTests
{
    // ── Mock HttpMessageHandler ──────────────────────────────────────────────

    private sealed class MockHttpMessageHandler : HttpMessageHandler
    {
        private readonly HttpResponseMessage _response;
        public HttpRequestMessage? LastRequest { get; private set; }

        public MockHttpMessageHandler(HttpResponseMessage response)
        {
            _response = response;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(_response);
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

    // ── CaptchaBypassSlice tests ─────────────────────────────────────────────

    [Fact]
    public async Task CaptchaBypassSlice_NoCaptchaSignal_ReturnsFetchResultUnchanged()
    {
        // Arrange
        var fetchResult = new FetchResult(
            Html: "<html><body>Normal page content, nothing suspicious.</body></html>",
            ResponseUrl: "https://example.com/page",
            StatusCode: 200);

        var handler = new MockHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.OK));
        var httpClient = new HttpClient(handler);
        var factory = new MockHttpClientFactory(httpClient);

        var captchaConfig = new CaptchaConfig();
        var slice = new CaptchaBypassSlice(factory, captchaConfig);
        var config = new BypassSliceConfig(Provider: "captcha", EndpointUrl: "http://localhost:9000/solve");

        // Act
        var result = await slice.ExecuteAsync((config, fetchResult));

        // Assert — no-op: result mirrors the original fetch result
        Assert.Equal(fetchResult.Html, result.Html);
        Assert.Equal(fetchResult.ResponseUrl, result.ResponseUrl);
        Assert.Equal(fetchResult.StatusCode, result.StatusCode);

        // The HTTP endpoint must NOT have been called
        Assert.Null(handler.LastRequest);
    }

    [Fact]
    public async Task CaptchaBypassSlice_CaptchaSignal_ThrowsWhenEndpointUrlNull()
    {
        // Arrange
        var fetchResult = new FetchResult(
            Html: "<html><body>Please solve the captcha to continue.</body></html>",
            ResponseUrl: "https://example.com/page",
            StatusCode: 403);

        var handler = new MockHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.OK));
        var httpClient = new HttpClient(handler);
        var factory = new MockHttpClientFactory(httpClient);

        var captchaConfig = new CaptchaConfig();
        var slice = new CaptchaBypassSlice(factory, captchaConfig);
        var config = new BypassSliceConfig(Provider: "captcha", EndpointUrl: null);

        // Act & Assert
        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => slice.ExecuteAsync((config, fetchResult)));
    }

    [Fact]
    public async Task CaptchaBypassSlice_CaptchaSignal_PostsToEndpointAndReturnsSolution()
    {
        // Arrange
        const string endpointUrl = "http://localhost:9000/solve";

        var solverResponseJson = """{"solution":"TOKEN123"}""";

        var responseMessage = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(solverResponseJson, Encoding.UTF8, "application/json")
        };

        var handler = new MockHttpMessageHandler(responseMessage);
        var httpClient = new HttpClient(handler);
        var factory = new MockHttpClientFactory(httpClient);

        var captchaConfig = new CaptchaConfig { ApiKey = "test-api-key", TimeoutMs = 30000 };
        var slice = new CaptchaBypassSlice(factory, captchaConfig);

        var fetchResult = new FetchResult(
            Html: "<html><body>Please solve the captcha to continue.</body></html>",
            ResponseUrl: "https://example.com/protected",
            StatusCode: 403);

        var config = new BypassSliceConfig(Provider: "captcha", EndpointUrl: endpointUrl);

        // Act
        var result = await slice.ExecuteAsync((config, fetchResult));

        // Assert — a POST must have been made to the endpoint
        Assert.NotNull(handler.LastRequest);
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Equal(endpointUrl, handler.LastRequest.RequestUri?.ToString());

        // The status code returned should be 200 (solved)
        Assert.Equal(200, result.StatusCode);
    }

    [Fact]
    public async Task CaptchaBypassSlice_CfChallenge_DetectedAsCaptchaSignal()
    {
        // Arrange
        const string endpointUrl = "http://localhost:9000/solve";

        var solverResponseJson = """{"solution":"CF_TOKEN"}""";

        var responseMessage = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(solverResponseJson, Encoding.UTF8, "application/json")
        };

        var handler = new MockHttpMessageHandler(responseMessage);
        var httpClient = new HttpClient(handler);
        var factory = new MockHttpClientFactory(httpClient);

        var captchaConfig = new CaptchaConfig();
        var slice = new CaptchaBypassSlice(factory, captchaConfig);

        var fetchResult = new FetchResult(
            Html: "<html><body><div class=\"cf-challenge\">Checking your browser…</div></body></html>",
            ResponseUrl: "https://example.com/cf-protected",
            StatusCode: 503);

        var config = new BypassSliceConfig(Provider: "captcha", EndpointUrl: endpointUrl);

        // Act
        var result = await slice.ExecuteAsync((config, fetchResult));

        // Assert — cf-challenge is detected as a captcha signal; endpoint IS called
        Assert.NotNull(handler.LastRequest);
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Equal(200, result.StatusCode);
    }

    [Fact]
    public async Task CaptchaBypassSlice_SolverReturnsNonSuccessStatus_ThrowsHttpRequestException()
    {
        // Arrange
        const string endpointUrl = "http://localhost:9000/solve";

        var responseMessage = new HttpResponseMessage(HttpStatusCode.BadRequest);

        var handler = new MockHttpMessageHandler(responseMessage);
        var httpClient = new HttpClient(handler);
        var factory = new MockHttpClientFactory(httpClient);

        var captchaConfig = new CaptchaConfig { ApiKey = "test-api-key" };
        var slice = new CaptchaBypassSlice(factory, captchaConfig);

        var fetchResult = new FetchResult(
            Html: "<html><body>Please solve the captcha to continue.</body></html>",
            ResponseUrl: "https://example.com/protected",
            StatusCode: 403);

        var config = new BypassSliceConfig(Provider: "captcha", EndpointUrl: endpointUrl);

        // Act & Assert — EnsureSuccessStatusCode throws HttpRequestException on non-2xx
        await Assert.ThrowsAsync<HttpRequestException>(
            () => slice.ExecuteAsync((config, fetchResult)));
    }

    // ── CaptchaConfig default values ─────────────────────────────────────────

    [Fact]
    public void CaptchaConfig_DefaultValues()
    {
        var config = new CaptchaConfig();

        Assert.Equal("none", config.Provider);
        Assert.Null(config.ApiKey);
        Assert.Equal(60000, config.TimeoutMs);
        Assert.Null(config.EndpointUrl);
    }

    // ── EngineConfig has CaptchaConfig and CaptchaProvider ───────────────────

    [Fact]
    public void EngineConfig_HasCaptchaConfigAndProvider()
    {
        var config = new EngineConfig();

        Assert.Equal("none", config.CaptchaProvider);
        Assert.NotNull(config.Captcha);
    }
}
