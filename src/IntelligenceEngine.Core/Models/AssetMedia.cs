namespace IntelligenceEngine.Core.Models;

/// <summary>
/// Represents a media file (image, video, audio, document) attached to an asset.
/// </summary>
public record AssetMedia
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid AssetId { get; init; }
    public string MediaType { get; init; } = string.Empty; // e.g. "image", "video", "audio"
    public string Url { get; init; } = string.Empty;
    public string? MimeType { get; init; }
    public long? FileSizeBytes { get; init; }
    public int? Width { get; init; }
    public int? Height { get; init; }
    public int? DurationSeconds { get; init; }
    public string? AltText { get; init; }
    public int SortOrder { get; init; }
}
