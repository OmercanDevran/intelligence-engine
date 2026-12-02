namespace IntelligenceEngine.Core.Config;

/// <summary>
/// Carries per-run contextual data through the pipeline.
/// </summary>
public sealed class PipelineContext
{
    /// <summary>Unique identifier for this pipeline run.</summary>
    public string RunId { get; init; } = Guid.NewGuid().ToString("N");

    /// <summary>Provider being processed in this run (e.g. "youtube").</summary>
    public string Provider { get; init; } = string.Empty;

    /// <summary>Arbitrary key/value metadata that slices can read and write.</summary>
    public Dictionary<string, object?> Items { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Effective engine configuration for this run.</summary>
    public EngineConfig Config { get; init; } = new();

    /// <summary>Cancellation token for the entire run.</summary>
    public CancellationToken CancellationToken { get; init; }

    /// <summary>Timestamp when the run was started.</summary>
    public DateTimeOffset StartedAt { get; init; } = DateTimeOffset.UtcNow;
}
