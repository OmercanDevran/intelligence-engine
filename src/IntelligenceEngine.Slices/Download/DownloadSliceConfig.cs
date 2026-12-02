namespace IntelligenceEngine.Slices.Download;

/// <summary>
/// Configuration shared by all download slice providers.
/// </summary>
public sealed class DownloadSliceConfig
{
    /// <summary>
    /// The provider to use: "http-direct", "yt-dlp", or "jdownloader".
    /// </summary>
    public string Provider { get; init; } = "http-direct";

    // ── http-direct ──────────────────────────────────────────────────────────

    /// <summary>Timeout for a single HTTP request (http-direct provider).</summary>
    public TimeSpan HttpTimeout { get; init; } = TimeSpan.FromSeconds(60);

    // ── yt-dlp ───────────────────────────────────────────────────────────────

    /// <summary>Path / command for the yt-dlp executable.</summary>
    public string YtDlpCommand { get; init; } = "yt-dlp";

    /// <summary>Extra arguments to pass to yt-dlp before the URL.</summary>
    public string YtDlpExtraArgs { get; init; } = string.Empty;

    // ── jdownloader ──────────────────────────────────────────────────────────

    /// <summary>Base URL of the JDownloader HTTP API (e.g. "http://localhost:9666").</summary>
    public string JDownloaderBaseUrl { get; init; } = "http://localhost:9666";

    /// <summary>Username for JDownloader API authentication.</summary>
    public string JDownloaderUsername { get; init; } = string.Empty;

    /// <summary>Password for JDownloader API authentication.</summary>
    public string JDownloaderPassword { get; init; } = string.Empty;

    /// <summary>How long to wait between JDownloader status polls.</summary>
    public TimeSpan JDownloaderPollInterval { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Maximum number of status polls before giving up.</summary>
    public int JDownloaderMaxPolls { get; init; } = 60;
}
