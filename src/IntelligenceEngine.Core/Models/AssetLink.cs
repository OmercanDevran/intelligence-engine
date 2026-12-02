namespace IntelligenceEngine.Core.Models;

/// <summary>
/// Represents an external hyperlink associated with an asset.
/// </summary>
public record AssetLink
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid AssetId { get; init; }
    public string Rel { get; init; } = string.Empty; // e.g. "canonical", "alternate", "related"
    public string Href { get; init; } = string.Empty;
    public string? Label { get; init; }
    public string? MediaType { get; init; }
}
