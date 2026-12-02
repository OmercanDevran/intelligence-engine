using System.Diagnostics;
using IntelligenceEngine.Core.Registry;

namespace IntelligenceEngine.Slices.Download;

/// <summary>
/// Downloads a URL by invoking the yt-dlp CLI tool.
/// The output file path is determined by yt-dlp; we redirect it to a temp path
/// via the <c>-o</c> argument.
/// </summary>
[SlicePlugin("yt-dlp", DisplayName = "yt-dlp Download")]
public sealed class YtDlpDownloadSlice : IDownloadSlice
{
    private readonly DownloadSliceConfig _config;

    public YtDlpDownloadSlice(DownloadSliceConfig config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>
    /// Builds the argument string that will be passed to the yt-dlp process.
    /// Exposed for unit testing without actually launching a process.
    /// </summary>
    /// <param name="url">The URL to download.</param>
    /// <param name="outputPath">The file path yt-dlp should write to.</param>
    /// <returns>The full argument string.</returns>
    public string BuildArgs(string url, string outputPath)
    {
        var extra = string.IsNullOrWhiteSpace(_config.YtDlpExtraArgs)
            ? string.Empty
            : _config.YtDlpExtraArgs.Trim() + " ";

        return $"{extra}-o \"{outputPath}\" \"{url}\"";
    }

    /// <inheritdoc />
    public async Task<DownloadResult> ExecuteAsync(string url, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);

        var tempPath = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        var psi = new ProcessStartInfo
        {
            FileName = _config.YtDlpCommand,
            Arguments = BuildArgs(url, tempPath),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = new Process { StartInfo = psi };
        process.Start();

        await process.WaitForExitAsync(cancellationToken);

        if (process.ExitCode != 0)
        {
            var stderr = await process.StandardError.ReadToEndAsync(cancellationToken);
            throw new InvalidOperationException($"yt-dlp exited with code {process.ExitCode}: {stderr}");
        }

        var sizeBytes = File.Exists(tempPath) ? new FileInfo(tempPath).Length : 0L;

        return new DownloadResult
        {
            LocalFilePath = tempPath,
            MimeType = null,
            SizeBytes = sizeBytes
        };
    }
}
