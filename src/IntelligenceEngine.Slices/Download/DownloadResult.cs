namespace IntelligenceEngine.Slices.Download;

/// <summary>
/// Holds the result of a download operation.
/// </summary>
public sealed class DownloadResult
{
    /// <summary>Absolute path to the downloaded file on local disk.</summary>
    public string LocalFilePath { get; init; } = string.Empty;

    /// <summary>MIME type of the downloaded content (may be null if unknown).</summary>
    public string? MimeType { get; init; }

    /// <summary>Size of the downloaded file in bytes.</summary>
    public long SizeBytes { get; init; }
}
