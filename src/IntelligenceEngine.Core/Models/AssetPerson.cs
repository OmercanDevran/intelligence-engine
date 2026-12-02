namespace IntelligenceEngine.Core.Models;

/// <summary>
/// Represents a person (author, contributor, subject) linked to an asset.
/// </summary>
public record AssetPerson
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid AssetId { get; init; }
    public string Role { get; init; } = string.Empty; // e.g. "author", "contributor", "subject"
    public string Name { get; init; } = string.Empty;
    public string? ExternalId { get; init; }
    public string? ProfileUrl { get; init; }
    public string? AvatarUrl { get; init; }
}
