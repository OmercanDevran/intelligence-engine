using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Registry;

namespace IntelligenceEngine.Slices.Intent;

/// <summary>
/// Intent classifier that calls any OpenAI-compatible LLM endpoint (Omniroute, OpenAI, Ollama).
/// Provider name: "llm".
/// </summary>
[SlicePlugin("llm", DisplayName = "LLM Intent Classifier (OpenAI-compatible)")]
public sealed class LlmIntentSlice : IIntentSlice
{
    private static readonly string[] KnownTypes =
        ["movie", "music", "book", "news", "finance", "person", "place", "general"];

    private readonly HttpClient _http;
    private readonly LlmConfig _config;

    public LlmIntentSlice(IHttpClientFactory httpClientFactory, LlmConfig config)
    {
        _http = httpClientFactory.CreateClient(nameof(LlmIntentSlice));
        _config = config;
    }

    public async Task<IntentResult> ExecuteAsync(string input, CancellationToken cancellationToken = default)
    {
        var noGenerateInstruction = _config.AllowGenerated
            ? string.Empty
            : "\n- Do NOT generate, invent, or infer information beyond what is present in the given query. Classify only what the query explicitly states.";

        var systemPrompt = $$"""
            You are a query classifier for a universal knowledge crawler.
            Given a user query, respond ONLY with a JSON object (no markdown, no explanation):
            {"assetType": "<type>", "canonicalQuery": "<normalized query>"}

            Valid assetType values: {{string.Join(", ", KnownTypes)}}

            Rules:
            - assetType must be exactly one of the valid values
            - canonicalQuery must be a cleaned, normalized version of the input (e.g. "The Matrix (1999 film)")
            - Respond with ONLY the JSON object, nothing else{{noGenerateInstruction}}
            """;

        var request = new ChatRequest
        {
            Model = _config.Model,
            MaxTokens = 150,
            Messages =
            [
                new() { Role = "system", Content = systemPrompt },
                new() { Role = "user", Content = input }
            ]
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_config.BaseUrl.TrimEnd('/')}/chat/completions")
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

        var content = completion.Choices[0].Message.Content?.Trim() ?? string.Empty;

        // Strip markdown code fences if model wrapped it
        if (content.StartsWith("```"))
        {
            var start = content.IndexOf('{');
            var end = content.LastIndexOf('}');
            if (start >= 0 && end > start)
                content = content[start..(end + 1)];
        }

        try
        {
            using var doc = JsonDocument.Parse(content);
            var assetType = doc.RootElement.GetProperty("assetType").GetString() ?? "general";
            var canonical = doc.RootElement.GetProperty("canonicalQuery").GetString() ?? input;

            if (!KnownTypes.Contains(assetType))
                assetType = "general";

            return new IntentResult(assetType, canonical);
        }
        catch (JsonException)
        {
            // LLM didn't follow format — fall back gracefully
            return new IntentResult("general", input);
        }
    }

    // Minimal OpenAI-compatible DTOs (private to this file)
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
