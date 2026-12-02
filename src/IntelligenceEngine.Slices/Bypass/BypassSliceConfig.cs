namespace IntelligenceEngine.Slices.Bypass;

/// <summary>
/// Configuration for a bypass slice, specifying the provider and optional endpoint URL.
/// </summary>
public sealed record BypassSliceConfig(
    string Provider = "none",
    string? EndpointUrl = null);
