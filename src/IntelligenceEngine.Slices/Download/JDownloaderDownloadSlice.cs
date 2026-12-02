using System.Net.Http.Json;
using System.Text.Json;
using IntelligenceEngine.Core.Registry;
using Microsoft.Extensions.Http;

namespace IntelligenceEngine.Slices.Download;

/// <summary>
/// Downloads a URL by submitting it to a JDownloader instance via its HTTP API,
/// then polling for completion.
/// </summary>
[SlicePlugin("jdownloader", DisplayName = "JDownloader Download")]
public sealed class JDownloaderDownloadSlice : IDownloadSlice
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly DownloadSliceConfig _config;

    public JDownloaderDownloadSlice(IHttpClientFactory httpClientFactory, DownloadSliceConfig config)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <inheritdoc />
    public async Task<DownloadResult> ExecuteAsync(string url, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);

        var client = _httpClientFactory.CreateClient("jdownloader");

        // ── 1. Add link ───────────────────────────────────────────────────────
        var addLinkPayload = new
        {
            links = url,
            packageName = $"download-{Guid.NewGuid():N}"
        };

        var addResponse = await client.PostAsJsonAsync(
            $"{_config.JDownloaderBaseUrl}/linkgrabberv2/addLinks",
            addLinkPayload,
            cancellationToken);

        addResponse.EnsureSuccessStatusCode();

        var addBody = await addResponse.Content.ReadAsStringAsync(cancellationToken);
        using var addDoc = JsonDocument.Parse(addBody);
        var packageId = addDoc.RootElement.TryGetProperty("id", out var idProp)
            ? idProp.GetInt64()
            : -1L;

        // ── 2. Poll status ────────────────────────────────────────────────────
        string? localPath = null;
        long sizeBytes = 0;

        for (int poll = 0; poll < _config.JDownloaderMaxPolls; poll++)
        {
            await Task.Delay(_config.JDownloaderPollInterval, cancellationToken);

            var statusResponse = await client.GetAsync(
                $"{_config.JDownloaderBaseUrl}/downloads/queryPackages?packageIds={packageId}",
                cancellationToken);

            if (!statusResponse.IsSuccessStatusCode)
                continue;

            var statusBody = await statusResponse.Content.ReadAsStringAsync(cancellationToken);
            using var statusDoc = JsonDocument.Parse(statusBody);

            if (statusDoc.RootElement.ValueKind == JsonValueKind.Array &&
                statusDoc.RootElement.GetArrayLength() > 0)
            {
                var pkg = statusDoc.RootElement[0];

                var status = pkg.TryGetProperty("status", out var sProp)
                    ? sProp.GetString()
                    : null;

                if (string.Equals(status, "Finished", StringComparison.OrdinalIgnoreCase))
                {
                    localPath = pkg.TryGetProperty("saveTo", out var pathProp)
                        ? pathProp.GetString()
                        : null;

                    sizeBytes = pkg.TryGetProperty("bytesTotal", out var sizeProp)
                        ? sizeProp.GetInt64()
                        : 0L;

                    break;
                }

                if (string.Equals(status, "Failed", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("JDownloader reported the download as failed.");
            }
        }

        if (localPath is null)
            throw new TimeoutException($"JDownloader did not finish the download within {_config.JDownloaderMaxPolls} polls.");

        return new DownloadResult
        {
            LocalFilePath = localPath,
            MimeType = null,
            SizeBytes = sizeBytes
        };
    }
}
