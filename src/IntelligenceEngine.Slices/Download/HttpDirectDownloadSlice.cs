using IntelligenceEngine.Core.Registry;

namespace IntelligenceEngine.Slices.Download;

/// <summary>
/// Downloads a URL by streaming it to a temporary file via <see cref="System.Net.Http.HttpClient"/>.
/// </summary>
[SlicePlugin("http-direct", DisplayName = "HTTP Direct Download")]
public sealed class HttpDirectDownloadSlice : IDownloadSlice
{
    private readonly HttpClient _httpClient;

    public HttpDirectDownloadSlice(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    /// <inheritdoc />
    public async Task<DownloadResult> ExecuteAsync(string url, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);

        using var response = await _httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        var mimeType = response.Content.Headers.ContentType?.MediaType;

        var tempPath = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        await using (var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            await response.Content.CopyToAsync(fileStream, cancellationToken);
        }

        var sizeBytes = new FileInfo(tempPath).Length;

        return new DownloadResult
        {
            LocalFilePath = tempPath,
            MimeType = mimeType,
            SizeBytes = sizeBytes
        };
    }
}
