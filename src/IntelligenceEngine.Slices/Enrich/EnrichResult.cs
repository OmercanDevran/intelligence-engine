using System.Text.Json;
using IntelligenceEngine.Core.Models;

namespace IntelligenceEngine.Slices.Enrich;

/// <summary>
/// Holds enrichment data returned by an <see cref="IEnrichSlice"/>.
/// This is an enriched partial representation of an <see cref="Asset"/>.
/// </summary>
public record EnrichResult
{
    /// <summary>The asset that was enriched.</summary>
    public Guid AssetId { get; init; }

    /// <summary>The provider that produced this enrichment.</summary>
    public string Provider { get; init; } = string.Empty;

    /// <summary>The enriched data as a JSON document.</summary>
    public JsonDocument Data { get; init; } = JsonDocument.Parse("{}");

    /// <summary>When the enrichment was produced.</summary>
    public DateTimeOffset EnrichedAt { get; init; } = DateTimeOffset.UtcNow;
}
