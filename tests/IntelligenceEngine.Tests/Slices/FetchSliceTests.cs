using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceEngine.Slices.Fetch;
using Xunit;

namespace IntelligenceEngine.Tests.Slices;

public class FetchSliceTests
{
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
}
