namespace IntelligenceEngine.Slices.Extract;

/// <summary>
/// Configuration for the extract slice.
/// </summary>
public sealed class ExtractSliceConfig
{
    /// <summary>
    /// The provider to use. Supported values: "html-to-markdown", "llm-stub".
    /// </summary>
    public string Provider { get; set; } = "html-to-markdown";
}
