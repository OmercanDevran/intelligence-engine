using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Slices.Fetch;
using Xunit;

namespace IntelligenceEngine.Tests.Slices;

public class FetchSliceTests
{
    private sealed class CapturingHttpMessageHandler : HttpMessageHandler
    {
        private readonly HttpResponseMessage _response;
        public HttpRequestMessage? LastRequest { get; private set; }

        public CapturingHttpMessageHandler(HttpResponseMessage response)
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

    // Keep old name for backward compat
    private sealed class MockHttpMessageHandler : HttpMessageHandler
    {
        private readonly HttpResponseMessage _response;

        public MockHttpMessageHandler(HttpResponseMessage response)
        {
            _response = response;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(_response);
    }

    [Fact]
    public async Task HttpDirectFetchSlice_ReturnsHtmlContent()
    {
        // Arrange
        const string expectedHtml = "<html><body>Hello World</body></html>";
        const string targetUrl = "https://example.com/page";

        var responseMessage = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(expectedHtml),
            RequestMessage = new HttpRequestMessage(HttpMethod.Get, targetUrl)
        };

        var handler = new MockHttpMessageHandler(responseMessage);
        var httpClient = new HttpClient(handler);
        var slice = new HttpDirectFetchSlice(httpClient);
        var config = new FetchSliceConfig(targetUrl);

        // Act
        var result = await slice.ExecuteAsync(config);

        // Assert
        Assert.Equal(expectedHtml, result.Html);
        Assert.Equal(targetUrl, result.ResponseUrl);
        Assert.Equal(200, result.StatusCode);
    }

    [Fact]
    public async Task HttpDirectFetchSlice_ReturnsCorrectStatusCode()
    {
        // Arrange
        const string targetUrl = "https://example.com/not-found";

        var responseMessage = new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("<html>Not Found</html>"),
            RequestMessage = new HttpRequestMessage(HttpMethod.Get, targetUrl)
        };

        var handler = new MockHttpMessageHandler(responseMessage);
        var httpClient = new HttpClient(handler);
        var slice = new HttpDirectFetchSlice(httpClient);
        var config = new FetchSliceConfig(targetUrl);

        // Act
        var result = await slice.ExecuteAsync(config);

        // Assert
        Assert.Equal(404, result.StatusCode);
    }

    [Fact]
    public async Task HttpDirectFetchSlice_UsesResponseUrlFromResponseMessage()
    {
        // Arrange
        const string originalUrl = "https://example.com/redirect";
        const string finalUrl = "https://example.com/final";

        var responseMessage = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html>Redirected</html>"),
            RequestMessage = new HttpRequestMessage(HttpMethod.Get, finalUrl)
        };

        var handler = new MockHttpMessageHandler(responseMessage);
        var httpClient = new HttpClient(handler);
        var slice = new HttpDirectFetchSlice(httpClient);
        var config = new FetchSliceConfig(originalUrl);

        // Act
        var result = await slice.ExecuteAsync(config);

        // Assert
        Assert.Equal(finalUrl, result.ResponseUrl);
    }

    [Fact]
    public async Task HttpDirectFetchSlice_SetsUserAgentHeader_WhenConfigured()
    {
        // Arrange
        const string targetUrl = "https://example.com/ua-test";
        const string expectedUa = "Mozilla/5.0 TestAgent/1.0";

        var responseMessage = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html>OK</html>"),
            RequestMessage = new HttpRequestMessage(HttpMethod.Get, targetUrl)
        };

        var handler = new CapturingHttpMessageHandler(responseMessage);
        var httpClient = new HttpClient(handler);
        var fetchConfig = new FetchConfig { UserAgents = [expectedUa] };
        var slice = new HttpDirectFetchSlice(httpClient, fetchConfig);
        var config = new FetchSliceConfig(targetUrl);

        // Act
        await slice.ExecuteAsync(config);

        // Assert
        Assert.NotNull(handler.LastRequest);
        Assert.True(handler.LastRequest!.Headers.TryGetValues("User-Agent", out var values));
        var actualUa = string.Join(" ", values);
        Assert.Equal(expectedUa, actualUa);
    }

    [Fact]
    public async Task HttpDirectFetchSlice_RotatesUserAgents_RoundRobin()
    {
        // Arrange
        const string targetUrl = "https://example.com/rotate";
        var uas = new[]
        {
            "Mozilla/5.0 Agent1/1.0",
            "Mozilla/5.0 Agent2/2.0",
            "Mozilla/5.0 Agent3/3.0"
        };

        var fetchConfig = new FetchConfig { UserAgents = uas };

        // We'll track which UA was used each time
        var usedAgents = new List<string>();

        var handler = new DelegatingCapture(req =>
        {
            if (req.Headers.TryGetValues("User-Agent", out var vals))
                usedAgents.Add(string.Join(" ", vals));
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<html>ok</html>"),
                RequestMessage = req
            };
        });

        var httpClient = new HttpClient(handler);
        var slice = new HttpDirectFetchSlice(httpClient, fetchConfig);

        // Act — make 4 requests to verify wrap-around
        for (int i = 0; i < 4; i++)
            await slice.ExecuteAsync(new FetchSliceConfig(targetUrl));

        // Assert — first 3 should cover all 3 UAs; 4th should wrap to first
        Assert.Equal(uas[0], usedAgents[0]);
        Assert.Equal(uas[1], usedAgents[1]);
        Assert.Equal(uas[2], usedAgents[2]);
        Assert.Equal(uas[0], usedAgents[3]);
    }

    [Fact]
    public async Task HttpDirectFetchSlice_NoUserAgentHeader_WhenConfigEmpty()
    {
        // Arrange
        const string targetUrl = "https://example.com/no-ua";

        var responseMessage = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html>OK</html>"),
            RequestMessage = new HttpRequestMessage(HttpMethod.Get, targetUrl)
        };

        var handler = new CapturingHttpMessageHandler(responseMessage);
        var httpClient = new HttpClient(handler);
        // FetchConfig with empty UserAgents (default)
        var fetchConfig = new FetchConfig { UserAgents = [] };
        var slice = new HttpDirectFetchSlice(httpClient, fetchConfig);

        // Act
        await slice.ExecuteAsync(new FetchSliceConfig(targetUrl));

        // Assert — no User-Agent header should be set by the slice
        Assert.NotNull(handler.LastRequest);
        Assert.False(handler.LastRequest!.Headers.Contains("User-Agent"));
    }

    /// <summary>Minimal delegating handler for inline request inspection.</summary>
    private sealed class DelegatingCapture : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public DelegatingCapture(Func<HttpRequestMessage, HttpResponseMessage> handler)
            => _handler = handler;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(_handler(request));
    }
}
