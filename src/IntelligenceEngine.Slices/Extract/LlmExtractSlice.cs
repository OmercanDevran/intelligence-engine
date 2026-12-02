using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Registry;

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
              "type": "movie|music|book|person|place|news|finance|general",
              "tags": ["tag1", "tag2"],
              "facts": {"key": "value"},
              "confidence": 0.0 to 1.0
            }
            """ + noGenerateInstruction;

        var request = new ChatRequest
        {
            Model = _config.Model,
            MaxTokens = _config.MaxTokens,
            Messages =
            [
                new() { Role = "system", Content = systemPrompt },
                new() { Role = "user", Content = $"Extract structured data from this content:\n\n{truncated}" }
            ]
        };

        using var req = new HttpRequestMessage(
            HttpMethod.Post,
            $"{_config.BaseUrl.TrimEnd('/')}/chat/completions")
        {
            Content = JsonContent.Create(request)
        };

        var apiKey = _config.ResolveApiKey();
        if (!string.IsNullOrWhiteSpace(apiKey))
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);

        var response = await _http.SendAsync(req, cancellationToken);
        response.EnsureSuccessStatusCode();

        var completion = await response.Content.ReadFromJsonAsync<ChatCompletion>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Empty response from LLM");

        var content = completion.Choices[0].Message.Content?.Trim() ?? "{}";

        // Strip markdown code fences
        if (content.StartsWith("```"))
        {
            var start = content.IndexOf('{');
            var end = content.LastIndexOf('}');
            if (start >= 0 && end > start)
                content = content[start..(end + 1)];
        }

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

    private sealed record ChatRequest
    {
        [JsonPropertyName("model")] public string Model { get; init; } = string.Empty;
        [JsonPropertyName("messages")] public List<ChatMessage> Messages { get; init; } = [];
        [JsonPropertyName("max_tokens")] public int MaxTokens { get; init; } = 1024;
    }

    private sealed record ChatMessage
    {
        [JsonPropertyName("role")] public string Role { get; init; } = string.Empty;
        [JsonPropertyName("content")] public string Content { get; init; } = string.Empty;
    }

    private sealed record ChatCompletion
    {
        [JsonPropertyName("choices")] public List<ChatChoice> Choices { get; init; } = [];
    }

    private sealed record ChatChoice
    {
        [JsonPropertyName("message")] public ChatMessage Message { get; init; } = new();
    }
}
