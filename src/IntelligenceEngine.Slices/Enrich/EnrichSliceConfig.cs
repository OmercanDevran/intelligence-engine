namespace IntelligenceEngine.Slices.Enrich;

/// <summary>
/// Base configuration for all enrich slices.
/// </summary>
public record EnrichSliceConfig
{
    /// <summary>The provider name this configuration applies to.</summary>
    public string Provider { get; init; } = string.Empty;
}

/// <summary>
/// Configuration for the TMDB enrich stub.
/// </summary>
public record TmdbEnrichConfig : EnrichSliceConfig
{
    /// <summary>TMDB API key (unused in stub mode; required for real HTTP calls).</summary>
    public string ApiKey { get; init; } = string.Empty;
}
