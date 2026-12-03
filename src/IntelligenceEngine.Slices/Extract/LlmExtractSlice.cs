using System.Text.Json;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Registry;
using IntelligenceEngine.Slices.Common;

namespace IntelligenceEngine.Slices.Extract;

/// <summary>
/// Extract slice that uses an LLM to extract structured data from markdown content.
/// Provider name: "llm".
/// </summary>
[SlicePlugin("llm", DisplayName = "LLM Structured Extract (OpenAI-compatible)")]
public sealed class LlmExtractSlice : IExtractSlice
{
    private readonly HttpClient _http;
    private readonly LlmConfig _config;

    public LlmExtractSlice(IHttpClientFactory httpClientFactory, LlmConfig config)
    {
        _http = httpClientFactory.CreateClient(nameof(LlmExtractSlice));
        _config = config;
    }

    public async Task<ExtractResult> ExecuteAsync(string input, CancellationToken cancellationToken = default)
    {
        // Truncate to avoid huge prompts — LLM only needs the key content
        var truncated = input.Length > 8000 ? input[..8000] + "\n\n[content truncated]" : input;

        var noGenerateInstruction = _config.AllowGenerated
            ? string.Empty
            : "\nIMPORTANT: Only extract information that is explicitly present in the provided content. Do NOT generate, invent, or infer any data from your own knowledge.";

        var systemPrompt = """
            You are a structured data extractor. Given markdown content about a topic, extract key facts.
            Respond ONLY with a valid JSON object (no markdown fences, no explanation) containing:
            {
              "title": "primary title or name",
              "summary": "2-3 sentence summary",
              "year": null or number,
              "type": "movie|series|music|book|person|place|news|finance|adult|general",
              "isAdult": false,
              "imageUrl": null or "https://...",
              "tags": ["tag1", "tag2"],
              "facts": {"key": "value"},
              "confidence": 0.0 to 1.0
            }
            """ + noGenerateInstruction;

        var content = await OpenAiChatClient.SendCompletionAsync(
            _http,
            _config,
            systemPrompt,
            $"Extract structured data from this content:\n\n{truncated}",
            _config.MaxTokens,
            cancellationToken);

        content = string.IsNullOrWhiteSpace(content) ? "{}" : OpenAiChatClient.StripJsonEnvelope(content);

        JsonDocument? parsed = null;
        try
        {
            parsed = JsonDocument.Parse(content);
        }
        catch (JsonException)
        {
            parsed = JsonDocument.Parse("{}");
        }

        return new ExtractResult
        {
            Markdown = input,
            Data = parsed
        };
    }
}
