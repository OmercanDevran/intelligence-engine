using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Slices.Fetch;
using Xunit;

namespace IntelligenceEngine.Tests.Slices;

public class SearXngFetchSliceTests
{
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

    private static (SearXngFetchSlice slice, MockHttpMessageHandler handler) BuildSlice(
        HttpResponseMessage response,
        SearXngConfig? config = null)
    {
        var handler = new MockHttpMessageHandler(response);
        var httpClient = new HttpClient(handler);
        var cfg = config ?? new SearXngConfig
        {
            BaseUrl = "http://searxng.local",
            Format = "json",
            Categories = "general",
            Language = "auto"
        };
        return (new SearXngFetchSlice(httpClient, cfg), handler);
    }

    [Fact]
    public async Task SearXngFetchSlice_BuildsCorrectUrl_WithEncodedQueryParams()
    {
        // Arrange
        // Use a simple query without special chars to avoid HttpClient URI re-encoding ambiguity.
        const string searchQuery = "hello+world";
        var expectedEncodedQuery = Uri.EscapeDataString(searchQuery);

        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"results\":[]}")
        };
        var (slice, handler) = BuildSlice(response);
        var config = new FetchSliceConfig(searchQuery);

        // Act
        var result = await slice.ExecuteAsync(config);

        // Assert: the ResponseUrl stored in FetchResult is the constructed URL string, before HttpClient normalises it.
        Assert.Contains($"q={expectedEncodedQuery}", result.ResponseUrl);
        Assert.Contains("format=json", result.ResponseUrl);
        Assert.Contains("categories=general", result.ResponseUrl);
        Assert.Contains("language=auto", result.ResponseUrl);
        Assert.Contains("/search", result.ResponseUrl);
    }

    [Fact]
    public async Task SearXngFetchSlice_ReturnsJsonBodyInHtmlField()
    {
        // Arrange
        const string jsonBody = "{\"results\":[{\"title\":\"Test\",\"url\":\"https://example.com\"}]}";
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(jsonBody)
        };
        var (slice, _) = BuildSlice(response);
        var config = new FetchSliceConfig("test query");

        // Act
        var result = await slice.ExecuteAsync(config);

        // Assert
        Assert.Equal(jsonBody, result.Html);
        Assert.Equal(200, result.StatusCode);
    }

    [Fact]
    public async Task SearXngFetchSlice_HandlesHttpErrorCodesGracefully()
    {
        // Arrange
        const string errorBody = "{\"error\":\"Internal Server Error\"}";
        var response = new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent(errorBody)
        };
        var (slice, _) = BuildSlice(response);
        var config = new FetchSliceConfig("some query");

        // Act
        var result = await slice.ExecuteAsync(config);

        // Assert
        Assert.Equal(500, result.StatusCode);
        Assert.Equal(errorBody, result.Html);
    }

    [Fact]
    public async Task SearXngFetchSlice_Uses_BaseUrl_FromConfig()
    {
        // Arrange
        var customConfig = new SearXngConfig
        {
            BaseUrl = "https://custom-searxng.example.com",
            Format = "json",
            Categories = "news",
            Language = "en"
        };
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"results\":[]}")
        };
        var (slice, handler) = BuildSlice(response, customConfig);
        var config = new FetchSliceConfig("news topic");

        // Act
        await slice.ExecuteAsync(config);

        // Assert
        var requestUri = handler.LastRequest!.RequestUri!.ToString();
        Assert.StartsWith("https://custom-searxng.example.com/search", requestUri);
        Assert.Contains("categories=news", requestUri);
        Assert.Contains("language=en", requestUri);
    }
}
