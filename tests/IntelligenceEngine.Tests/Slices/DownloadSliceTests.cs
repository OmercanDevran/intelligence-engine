using System.Net;
using System.Net.Http.Json;
using IntelligenceEngine.Slices.Download;
using Xunit;

namespace IntelligenceEngine.Tests.Slices;

// ── Helpers ───────────────────────────────────────────────────────────────────

/// <summary>
/// A minimal <see cref="HttpMessageHandler"/> that returns a fixed response.
/// </summary>
file sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

    public FakeHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
        => _handler = handler;

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
        => Task.FromResult(_handler(request));
}

/// <summary>
/// A minimal <see cref="IHttpClientFactory"/> backed by a named handler map.
/// </summary>
file sealed class FakeHttpClientFactory : IHttpClientFactory
{
    private readonly Dictionary<string, HttpMessageHandler> _handlers;

    public FakeHttpClientFactory(Dictionary<string, HttpMessageHandler> handlers)
        => _handlers = handlers;

    public HttpClient CreateClient(string name)
    {
        if (_handlers.TryGetValue(name, out var handler))
            return new HttpClient(handler);
        return new HttpClient();
    }
}

// ── Tests ─────────────────────────────────────────────────────────────────────

public class DownloadSliceTests
{
    // ── HttpDirectDownloadSlice ───────────────────────────────────────────────

    [Fact]
    public async Task HttpDirectDownloadSlice_WritesBodyToTempFile()
    {
        const string expectedContent = "Hello, download slice!";
        const string expectedMime = "text/plain";

        var handler = new FakeHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(expectedContent, System.Text.Encoding.UTF8, expectedMime)
            };
            return response;
        });

        var httpClient = new HttpClient(handler);
        var slice = new HttpDirectDownloadSlice(httpClient);

        var result = await slice.ExecuteAsync("http://fake.test/file.txt");

        try
        {
            Assert.False(string.IsNullOrEmpty(result.LocalFilePath));
            Assert.True(File.Exists(result.LocalFilePath), "Downloaded file should exist on disk.");
            var actual = await File.ReadAllTextAsync(result.LocalFilePath);
            Assert.Equal(expectedContent, actual);
            Assert.Equal(expectedMime, result.MimeType);
            Assert.True(result.SizeBytes > 0);
        }
        finally
        {
            if (File.Exists(result.LocalFilePath))
                File.Delete(result.LocalFilePath);
        }
    }

    [Fact]
    public async Task HttpDirectDownloadSlice_ThrowsOn4xx()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.NotFound));

        var httpClient = new HttpClient(handler);
        var slice = new HttpDirectDownloadSlice(httpClient);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => slice.ExecuteAsync("http://fake.test/missing.txt"));
    }

    [Fact]
    public async Task HttpDirectDownloadSlice_ThrowsOnEmptyUrl()
    {
        var slice = new HttpDirectDownloadSlice(new HttpClient());

        await Assert.ThrowsAsync<ArgumentException>(
            () => slice.ExecuteAsync("   "));
    }

    // ── YtDlpDownloadSlice ────────────────────────────────────────────────────

    [Fact]
    public void YtDlpDownloadSlice_BuildArgs_ContainsUrlAndOutputPath()
    {
        var config = new DownloadSliceConfig { YtDlpCommand = "yt-dlp" };
        var slice = new YtDlpDownloadSlice(config);

        var args = slice.BuildArgs("https://example.com/video", "/tmp/output.mp4");

        Assert.Contains("https://example.com/video", args);
        Assert.Contains("/tmp/output.mp4", args);
        Assert.Contains("-o", args);
    }

    [Fact]
    public void YtDlpDownloadSlice_BuildArgs_IncludesExtraArgs()
    {
        var config = new DownloadSliceConfig
        {
            YtDlpCommand = "yt-dlp",
            YtDlpExtraArgs = "--no-playlist"
        };
        var slice = new YtDlpDownloadSlice(config);

        var args = slice.BuildArgs("https://example.com/video", "/tmp/output.mp4");

        Assert.Contains("--no-playlist", args);
        // Extra args should come BEFORE -o and the URL
        var extraIdx = args.IndexOf("--no-playlist", StringComparison.Ordinal);
        var oIdx = args.IndexOf("-o", StringComparison.Ordinal);
        Assert.True(extraIdx < oIdx, "Extra args should precede -o flag");
    }

    [Fact]
    public void YtDlpDownloadSlice_BuildArgs_NoExtraArgs_DoesNotHaveLeadingSpace()
    {
        var config = new DownloadSliceConfig { YtDlpCommand = "yt-dlp", YtDlpExtraArgs = "" };
        var slice = new YtDlpDownloadSlice(config);

        var args = slice.BuildArgs("https://example.com/video", "/tmp/output.mp4");

        Assert.False(args.StartsWith(' '), "Args should not start with a space when no extra args.");
        Assert.StartsWith("-o", args);
    }

    [Fact]
    public void YtDlpDownloadSlice_Constructor_ThrowsOnNullConfig()
    {
        Assert.Throws<ArgumentNullException>(() => new YtDlpDownloadSlice(null!));
    }

    // ── JDownloaderDownloadSlice ──────────────────────────────────────────────

    [Fact]
    public async Task JDownloaderDownloadSlice_PostsToAddLinksEndpoint()
    {
        const string baseUrl = "http://jd.test:9666";
        var capturedRequests = new List<string>();

        // Response for addLinks: returns a package id
        // Response for queryPackages: returns finished status immediately
        var handler = new FakeHttpMessageHandler(request =>
        {
            var path = request.RequestUri!.PathAndQuery;
            capturedRequests.Add(path);

            if (path.Contains("addLinks"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"id\":42}", System.Text.Encoding.UTF8, "application/json")
                };
            }

            if (path.Contains("queryPackages"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        "[{\"status\":\"Finished\",\"saveTo\":\"/downloads/file.mp4\",\"bytesTotal\":1024}]",
                        System.Text.Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var factory = new FakeHttpClientFactory(new Dictionary<string, HttpMessageHandler>
        {
            ["jdownloader"] = handler
        });

        var config = new DownloadSliceConfig
        {
            Provider = "jdownloader",
            JDownloaderBaseUrl = baseUrl,
            JDownloaderPollInterval = TimeSpan.Zero, // no delay in tests
            JDownloaderMaxPolls = 5
        };

        var slice = new JDownloaderDownloadSlice(factory, config);
        var result = await slice.ExecuteAsync("https://example.com/video.mp4");

        Assert.True(capturedRequests.Any(r => r.Contains("addLinks")),
            "Should POST to addLinks endpoint");
        Assert.True(capturedRequests.Any(r => r.Contains("queryPackages")),
            "Should GET queryPackages endpoint");
        Assert.Equal("/downloads/file.mp4", result.LocalFilePath);
        Assert.Equal(1024L, result.SizeBytes);
    }

    [Fact]
    public async Task JDownloaderDownloadSlice_ThrowsOnFailedStatus()
    {
        const string baseUrl = "http://jd.test:9666";

        var handler = new FakeHttpMessageHandler(request =>
        {
            var path = request.RequestUri!.PathAndQuery;

            if (path.Contains("addLinks"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"id\":1}", System.Text.Encoding.UTF8, "application/json")
                };
            }

            if (path.Contains("queryPackages"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        "[{\"status\":\"Failed\"}]",
                        System.Text.Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var factory = new FakeHttpClientFactory(new Dictionary<string, HttpMessageHandler>
        {
            ["jdownloader"] = handler
        });

        var config = new DownloadSliceConfig
        {
            Provider = "jdownloader",
            JDownloaderBaseUrl = baseUrl,
            JDownloaderPollInterval = TimeSpan.Zero,
            JDownloaderMaxPolls = 3
        };

        var slice = new JDownloaderDownloadSlice(factory, config);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => slice.ExecuteAsync("https://example.com/video.mp4"));
    }

    [Fact]
    public async Task JDownloaderDownloadSlice_ThrowsTimeoutWhenNeverFinished()
    {
        const string baseUrl = "http://jd.test:9666";

        var handler = new FakeHttpMessageHandler(request =>
        {
            var path = request.RequestUri!.PathAndQuery;

            if (path.Contains("addLinks"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"id\":1}", System.Text.Encoding.UTF8, "application/json")
                };
            }

            if (path.Contains("queryPackages"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        "[{\"status\":\"Downloading\"}]",
                        System.Text.Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var factory = new FakeHttpClientFactory(new Dictionary<string, HttpMessageHandler>
        {
            ["jdownloader"] = handler
        });

        var config = new DownloadSliceConfig
        {
            Provider = "jdownloader",
            JDownloaderBaseUrl = baseUrl,
            JDownloaderPollInterval = TimeSpan.Zero,
            JDownloaderMaxPolls = 2
        };

        var slice = new JDownloaderDownloadSlice(factory, config);

        await Assert.ThrowsAsync<TimeoutException>(
            () => slice.ExecuteAsync("https://example.com/video.mp4"));
    }

    // ── Registration / attribute ──────────────────────────────────────────────

    [Fact]
    public void SlicePlugin_HttpDirect_HasCorrectProvider()
    {
        var attr = typeof(HttpDirectDownloadSlice)
            .GetCustomAttributes(typeof(IntelligenceEngine.Core.Registry.SlicePluginAttribute), false)
            .Cast<IntelligenceEngine.Core.Registry.SlicePluginAttribute>()
            .Single();

        Assert.Equal("http-direct", attr.Provider);
    }

    [Fact]
    public void SlicePlugin_YtDlp_HasCorrectProvider()
    {
        var attr = typeof(YtDlpDownloadSlice)
            .GetCustomAttributes(typeof(IntelligenceEngine.Core.Registry.SlicePluginAttribute), false)
            .Cast<IntelligenceEngine.Core.Registry.SlicePluginAttribute>()
            .Single();

        Assert.Equal("yt-dlp", attr.Provider);
    }

    [Fact]
    public void SlicePlugin_JDownloader_HasCorrectProvider()
    {
        var attr = typeof(JDownloaderDownloadSlice)
            .GetCustomAttributes(typeof(IntelligenceEngine.Core.Registry.SlicePluginAttribute), false)
            .Cast<IntelligenceEngine.Core.Registry.SlicePluginAttribute>()
            .Single();

        Assert.Equal("jdownloader", attr.Provider);
    }
}
