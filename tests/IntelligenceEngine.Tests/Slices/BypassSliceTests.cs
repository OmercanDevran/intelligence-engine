using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceEngine.Slices.Bypass;
using IntelligenceEngine.Slices.Fetch;
using Xunit;

namespace IntelligenceEngine.Tests.Slices;

public class BypassSliceTests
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

    // ── NoneBypassSlice tests ────────────────────────────────────────────────

    [Fact]
    public async Task NoneBypassSlice_ReturnsFetchResultUnchanged()
    {
        // Arrange
        var fetchResult = new FetchResult(
            Html: "<html><body>Test</body></html>",
            ResponseUrl: "https://example.com/page",
            StatusCode: 200);

        var config = new BypassSliceConfig(Provider: "none");
        var slice = new NoneBypassSlice();

        // Act
        var result = await slice.ExecuteAsync((config, fetchResult));

        // Assert
        Assert.Equal(fetchResult.Html, result.Html);
        Assert.Equal(fetchResult.ResponseUrl, result.ResponseUrl);
        Assert.Equal(fetchResult.StatusCode, result.StatusCode);
    }

    [Fact]
    public async Task NoneBypassSlice_PreservesStatusCode()
    {
        // Arrange
        var fetchResult = new FetchResult(
            Html: "<html>Not Found</html>",
            ResponseUrl: "https://example.com/missing",
            StatusCode: 404);

        var config = new BypassSliceConfig(Provider: "none");
        var slice = new NoneBypassSlice();

        // Act
        var result = await slice.ExecuteAsync((config, fetchResult));

        // Assert
        Assert.Equal(404, result.StatusCode);
    }

    // ── FlareSolverrBypassSlice tests ────────────────────────────────────────

    [Fact]
    public async Task FlareSolverrBypassSlice_PostsToEndpointAndParsesResponse()
    {
        // Arrange
        const string expectedHtml = "<html><body>Cloudflare Bypassed</body></html>";
        const string expectedUrl = "https://example.com/protected";

        var flareSolverrResponseJson = $$"""
        {
            "status": "ok",
            "message": "Challenge solved!",
            "solution": {
                "url": "{{expectedUrl}}",
                "status": 200,
                "response": "{{expectedHtml}}"
            }
        }
        """;

        var responseMessage = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(flareSolverrResponseJson, Encoding.UTF8, "application/json")
        };

        var handler = new MockHttpMessageHandler(responseMessage);
        var httpClient = new HttpClient(handler);
        var factory = new MockHttpClientFactory(httpClient);

        var slice = new FlareSolverrBypassSlice(factory);

        var fetchResult = new FetchResult(
            Html: "<html>Bot-protected content</html>",
            ResponseUrl: "https://example.com/protected",
            StatusCode: 403);

        var config = new BypassSliceConfig(
            Provider: "flaresolverr",
            EndpointUrl: "http://localhost:8191/v1");

        // Act
        var result = await slice.ExecuteAsync((config, fetchResult));

        // Assert
        Assert.Equal(expectedHtml, result.Html);
        Assert.Equal(expectedUrl, result.ResponseUrl);
        Assert.Equal(200, result.StatusCode);
    }

    [Fact]
    public async Task FlareSolverrBypassSlice_SendsCorrectPayload()
    {
        // Arrange
        const string fetchUrl = "https://example.com/protected-page";
        const string endpointUrl = "http://localhost:8191/v1";

        var flareSolverrResponseJson = """
        {
            "status": "ok",
            "solution": {
                "url": "https://example.com/protected-page",
                "status": 200,
                "response": "<html>Content</html>"
            }
        }
        """;

        var responseMessage = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(flareSolverrResponseJson, Encoding.UTF8, "application/json")
        };

        var handler = new MockHttpMessageHandler(responseMessage);
        var httpClient = new HttpClient(handler);
        var factory = new MockHttpClientFactory(httpClient);

        var slice = new FlareSolverrBypassSlice(factory);

        var fetchResult = new FetchResult(
            Html: "",
            ResponseUrl: fetchUrl,
            StatusCode: 200);

        var config = new BypassSliceConfig(
            Provider: "flaresolverr",
            EndpointUrl: endpointUrl);

        // Act
        await slice.ExecuteAsync((config, fetchResult));

        // Assert - verify the request was sent to the right endpoint
        Assert.NotNull(handler.LastRequest);
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Equal(endpointUrl, handler.LastRequest.RequestUri?.ToString());
    }

    [Fact]
    public async Task FlareSolverrBypassSlice_ThrowsWhenEndpointUrlIsNull()
    {
        // Arrange
        var responseMessage = new HttpResponseMessage(HttpStatusCode.OK);
        var handler = new MockHttpMessageHandler(responseMessage);
        var httpClient = new HttpClient(handler);
        var factory = new MockHttpClientFactory(httpClient);

        var slice = new FlareSolverrBypassSlice(factory);

        var fetchResult = new FetchResult(
            Html: "",
            ResponseUrl: "https://example.com",
            StatusCode: 200);

        var config = new BypassSliceConfig(Provider: "flaresolverr", EndpointUrl: null);

        // Act & Assert
        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => slice.ExecuteAsync((config, fetchResult)));
    }
}
