namespace IntelligenceEngine.Slices.Intent;

/// <summary>
/// Configuration options shared by intent-slice providers.
/// </summary>
public sealed class IntentSliceConfig
{
    /// <summary>
    /// The provider to use. Supported values: "keyword", "openai-stub".
    /// Defaults to "keyword".
    /// </summary>
    public string Provider { get; init; } = "keyword";

    /// <summary>
    /// Asset type returned by the stub provider.
    /// Only relevant when <see cref="Provider"/> is "openai-stub".
    /// Defaults to "movie".
    /// </summary>
    public string StubAssetType { get; init; } = "movie";

    /// <summary>
    /// Canonical query returned by the stub provider.
    /// Only relevant when <see cref="Provider"/> is "openai-stub".
    /// Defaults to "stub query".
    /// </summary>
    public string StubCanonicalQuery { get; init; } = "stub query";
}
