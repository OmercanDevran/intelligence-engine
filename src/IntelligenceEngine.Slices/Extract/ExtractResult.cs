using System.Text.Json;

namespace IntelligenceEngine.Slices.Extract;

/// <summary>
/// The result produced by an extract slice, containing a Markdown representation
/// of the input and an optional structured JSON document.
/// </summary>
public sealed class ExtractResult
{
    /// <summary>The Markdown text derived from the input HTML.</summary>
    public string Markdown { get; init; } = string.Empty;

    /// <summary>Structured data extracted by the LLM (or a stub).</summary>
    public JsonDocument? Data { get; init; }
}
