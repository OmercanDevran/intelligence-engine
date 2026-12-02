namespace IntelligenceEngine.Core.Config;

/// <summary>
/// Root configuration for the intelligence engine.
/// </summary>
public sealed class EngineConfig
{
    public const string SectionName = "IntelligenceEngine";

    public BypassConfig Bypass { get; init; } = new();
    public DownloadConfig Download { get; init; } = new();
    public StoreConfig Store { get; init; } = new();
}
