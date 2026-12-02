using System.Text.Json;

namespace IntelligenceEngine.Core.Models;

/// <summary>
/// Represents a media asset ingested by the intelligence engine.
/// </summary>
public record Asset
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Provider { get; init; } = string.Empty;
    public string ExternalId { get; init; } = string.Empty;

    /// <summary>Detected asset type (e.g. "movie", "book", "music", "series", "unknown").</summary>
    public string AssetType { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }
    public DateTimeOffset? PublishedAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ExpiresAt { get; init; }

    /// <summary>Raw provider metadata stored as JSON.</summary>
    public JsonDocument? RawMetadata { get; init; }

    /// <summary>Enriched/computed attributes stored as JSON.</summary>
    public JsonDocument? Enrichments { get; init; }

    // Navigation properties
    public IReadOnlyList<AssetMedia> Media { get; init; } = [];
    public IReadOnlyList<AssetLink> Links { get; init; } = [];
    public IReadOnlyList<AssetPerson> People { get; init; } = [];
    public IReadOnlyList<SourceRecord> Sources { get; init; } = [];
}
