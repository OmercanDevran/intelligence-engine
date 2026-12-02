namespace IntelligenceEngine.Core.Models;

/// <summary>
/// Tracks provenance: which pipeline run ingested or updated this asset.
/// </summary>
public record SourceRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid AssetId { get; init; }
    public string Provider { get; init; } = string.Empty;
    public string? RunId { get; init; }
    public DateTimeOffset FetchedAt { get; init; } = DateTimeOffset.UtcNow;
    public string? SourceUrl { get; init; }
    public string? ETag { get; init; }
    public string? Checksum { get; init; }
}
