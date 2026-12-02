using System.Text.Json;
using IntelligenceEngine.Core.Registry;

namespace IntelligenceEngine.Slices.Extract;

/// <summary>
/// A stub extract slice that returns a fixed structured JSON result without
/// making any network calls. Useful for testing and pipeline development.
/// Provider name: "llm-stub".
/// </summary>
[SlicePlugin("llm-stub", DisplayName = "LLM Stub Extract")]
public sealed class LlmStubExtractSlice : IExtractSlice
{
    private static readonly JsonDocument _stubData = JsonDocument.Parse("""
        {
            "title": "Stub Title",
            "summary": "This is a stub summary returned without any LLM network call.",
            "tags": ["stub", "test"],
            "confidence": 1.0
        }
        """);

    /// <inheritdoc/>
    public Task<ExtractResult> ExecuteAsync(string input, CancellationToken cancellationToken = default)
    {
        var result = new ExtractResult
        {
            Markdown = input,
            Data = _stubData
        };
        return Task.FromResult(result);
    }
}
