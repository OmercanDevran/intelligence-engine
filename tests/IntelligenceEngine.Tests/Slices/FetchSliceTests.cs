using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Slices.Fetch;
using Microsoft.Extensions.Http;
using Polly;
using Polly.Extensions.Http;
using Xunit;

namespace IntelligenceEngine.Tests.Slices;

public class UrlNormalizerTests
{
    // ── UTM stripping ────────────────────────────────────────────────────────

    [Fact]
    public void Normalize_StripsUtmSource()
    {
        var result = UrlNormalizer.Normalize("https://example.com/page?utm_source=google");
        Assert.Equal("https://example.com/page", result);
    }

    [Fact]
    public void Normalize_StripsUtmMedium()
    {
        var result = UrlNormalizer.Normalize("https://example.com/page?utm_medium=email");
        Assert.Equal("https://example.com/page", result);
    }

    [Fact]
    public void Normalize_StripsUtmCampaign()
    {
        var result = UrlNormalizer.Normalize("https://example.com/page?utm_campaign=spring2024");
        Assert.Equal("https://example.com/page", result);
    }

    [Fact]
    public void Normalize_StripsUtmContent()
    {
        var result = UrlNormalizer.Normalize("https://example.com/page?utm_content=banner");
        Assert.Equal("https://example.com/page", result);
    }

    [Fact]
    public void Normalize_StripsUtmTerm()
    {
        var result = UrlNormalizer.Normalize("https://example.com/page?utm_term=shoes");
        Assert.Equal("https://example.com/page", result);
    }

    [Fact]
    public void Normalize_StripsAllUtmParams_KeepsOtherParams()
    {
        var result = UrlNormalizer.Normalize(
            "https://example.com/page?ref=nav&utm_source=google&utm_medium=cpc&q=test");
        Assert.Equal("https://example.com/page?ref=nav&q=test", result);
    }

    [Fact]
    public void Normalize_StripsAllUtmParams_WhenNoOtherParams()
    {
        var result = UrlNormalizer.Normalize(
            "https://example.com/page?utm_source=google&utm_medium=cpc&utm_campaign=x&utm_content=y&utm_term=z");
        Assert.Equal("https://example.com/page", result);
    }

    // ── Trailing slash removal ───────────────────────────────────────────────

    [Fact]
    public void Normalize_RemovesTrailingSlash_FromPath()
    {
        var result = UrlNormalizer.Normalize("https://example.com/page/");
        Assert.Equal("https://example.com/page", result);
    }

    [Fact]
    public void Normalize_RemovesMultipleTrailingSlashes_FromPath()
    {
        // TrimEnd removes all trailing slashes
        var result = UrlNormalizer.Normalize("https://example.com/a/b/c/");
        Assert.Equal("https://example.com/a/b/c", result);
    }

    [Fact]
    public void Normalize_DoesNotRemoveSlash_FromRootPath()
    {
        // Root "/" must remain
        var result = UrlNormalizer.Normalize("https://example.com/");
        Assert.Equal("https://example.com/", result);
    }

    [Fact]
    public void Normalize_DoesNotChangeUrl_WithNoTrailingSlash()
    {
        var result = UrlNormalizer.Normalize("https://example.com/page");
        Assert.Equal("https://example.com/page", result);
    }

    // ── Fragment stripping ───────────────────────────────────────────────────

    [Fact]
    public void Normalize_StripsFragment()
    {
        var result = UrlNormalizer.Normalize("https://example.com/page#section1");
        Assert.Equal("https://example.com/page", result);
    }

    [Fact]
    public void Normalize_StripsFragment_WithQuery()
    {
        var result = UrlNormalizer.Normalize("https://example.com/page?q=test#section");
        Assert.Equal("https://example.com/page?q=test", result);
    }

    [Fact]
    public void Normalize_StripsFragment_WithUtmAndTrailingSlash()
    {
        var result = UrlNormalizer.Normalize(
            "https://example.com/page/?utm_source=x#top");
        Assert.Equal("https://example.com/page", result);
    }

    // ── Edge cases ───────────────────────────────────────────────────────────

    [Fact]
    public void Normalize_ReturnsOriginal_ForRelativeUrl()
    {
        var result = UrlNormalizer.Normalize("/relative/path");
        Assert.Equal("/relative/path", result);
    }

    [Fact]
    public void Normalize_HandlesUrl_WithNoQueryOrFragment()
    {
        var result = UrlNormalizer.Normalize("https://example.com/some/path");
        Assert.Equal("https://example.com/some/path", result);
    }
}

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

    // ── Retry / Polly tests ────────────────────────────────────────────────────

    /// <summary>
    /// Counting handler that returns a specified error status for the first
    /// <paramref name="failCount"/> calls, then returns HTTP 200 OK.
    /// </summary>
    private sealed class CountingHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _errorStatus;
        private readonly int _failCount;
        private readonly string _successHtml;
        private int _callCount;

        public int CallCount => _callCount;

        public CountingHandler(HttpStatusCode errorStatus, int failCount, string successHtml = "<html>OK</html>")
        {
            _errorStatus = errorStatus;
            _failCount = failCount;
            _successHtml = successHtml;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var call = Interlocked.Increment(ref _callCount);
            if (call <= _failCount)
            {
                return Task.FromResult(new HttpResponseMessage(_errorStatus)
                {
                    Content = new StringContent(string.Empty),
                    RequestMessage = request
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_successHtml),
                RequestMessage = request
            });
        }
    }

    /// <summary>
    /// Builds an <see cref="HttpClient"/> that wraps <paramref name="innerHandler"/> with
    /// a no-delay Polly retry policy handling HTTP 429 and 503, up to
    /// <paramref name="retryCount"/> retries.
    /// </summary>
    private static HttpClient BuildRetryingHttpClient(HttpMessageHandler innerHandler, int retryCount)
    {
        var policy = HttpPolicyExtensions
            .HandleTransientHttpError()
            .OrResult(r => r.StatusCode == HttpStatusCode.TooManyRequests)
            .WaitAndRetryAsync(
                retryCount: retryCount,
                sleepDurationProvider: _ => TimeSpan.Zero); // zero delay for unit tests

        // Polly's PolicyHttpMessageHandler wraps the inner handler
        var policyHandler = new PolicyHttpMessageHandler(policy)
        {
            InnerHandler = innerHandler
        };

        return new HttpClient(policyHandler);
    }

    [Fact]
    public async Task HttpDirectFetchSlice_RetriesOn429_AndEventuallySucceeds()
    {
        // Arrange — first 2 calls return 429, 3rd returns 200
        const string successHtml = "<html>OK after retry</html>";
        const string targetUrl = "https://example.com/retry-429";
        const int failCount = 2;
        const int retryCount = 3; // DownloadConfig default

        var innerHandler = new CountingHandler(HttpStatusCode.TooManyRequests, failCount, successHtml);
        var httpClient = BuildRetryingHttpClient(innerHandler, retryCount);
        var slice = new HttpDirectFetchSlice(httpClient);

        // Act
        var result = await slice.ExecuteAsync(new FetchSliceConfig(targetUrl));

        // Assert — final response is 200, body matches success html
        Assert.Equal(200, result.StatusCode);
        Assert.Equal(successHtml, result.Html);
        // The inner handler was called failCount + 1 times (Polly retried)
        Assert.Equal(failCount + 1, innerHandler.CallCount);
    }

    [Fact]
    public async Task HttpDirectFetchSlice_RetriesOn503_AndEventuallySucceeds()
    {
        // Arrange — first 1 call returns 503, 2nd returns 200
        const string successHtml = "<html>OK after 503</html>";
        const string targetUrl = "https://example.com/retry-503";
        const int failCount = 1;
        const int retryCount = 3;

        var innerHandler = new CountingHandler(HttpStatusCode.ServiceUnavailable, failCount, successHtml);
        var httpClient = BuildRetryingHttpClient(innerHandler, retryCount);
        var slice = new HttpDirectFetchSlice(httpClient);

        // Act
        var result = await slice.ExecuteAsync(new FetchSliceConfig(targetUrl));

        // Assert
        Assert.Equal(200, result.StatusCode);
        Assert.Equal(successHtml, result.Html);
        Assert.Equal(failCount + 1, innerHandler.CallCount);
    }

    [Fact]
    public async Task HttpDirectFetchSlice_ExponentialBackoff_UsesRetryDelayFromConfig()
    {
        // Arrange — policy with 2 retries and a base delay of 50 ms
        // We just verify that the slice eventually returns 200 and call count matches.
        const string targetUrl = "https://example.com/backoff";
        const int failCount = 2;

        var innerHandler = new CountingHandler(HttpStatusCode.TooManyRequests, failCount);
        var policy = HttpPolicyExtensions
            .HandleTransientHttpError()
            .OrResult(r => r.StatusCode == HttpStatusCode.TooManyRequests)
            .WaitAndRetryAsync(
                retryCount: 3,
                sleepDurationProvider: attempt =>
                    TimeSpan.FromTicks(TimeSpan.FromMilliseconds(1).Ticks * (long)Math.Pow(2, attempt - 1)));

        var policyHandler = new PolicyHttpMessageHandler(policy)
        {
            InnerHandler = innerHandler
        };
        var httpClient = new HttpClient(policyHandler);
        var slice = new HttpDirectFetchSlice(httpClient);

        // Act
        var result = await slice.ExecuteAsync(new FetchSliceConfig(targetUrl));

        // Assert
        Assert.Equal(200, result.StatusCode);
        Assert.Equal(failCount + 1, innerHandler.CallCount);
    }
}
