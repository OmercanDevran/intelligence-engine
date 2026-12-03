using System.Text.Json;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Registry;
using IntelligenceEngine.Slices.Common;

namespace IntelligenceEngine.Slices.Intent;

/// <summary>
/// Intent classifier that calls any OpenAI-compatible LLM endpoint (Omniroute, OpenAI, Ollama).
/// Provider name: "llm".
/// </summary>
[SlicePlugin("llm", DisplayName = "LLM Intent Classifier (OpenAI-compatible)")]
public sealed class LlmIntentSlice : IIntentSlice
{
    private static readonly string[] KnownTypes =
        ["movie", "series", "music", "book", "news", "finance", "person", "place", "adult", "general"];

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
            - Use "adult" ONLY for NSFW / adult / XXX studios, scenes, or adult performer queries
            - canonicalQuery must be a cleaned, normalized version of the input (e.g. "The Matrix (1999 film)")
            - Respond with ONLY the JSON object, nothing else{{noGenerateInstruction}}
            """;

        var content = await OpenAiChatClient.SendCompletionAsync(
            _http,
            _config,
            systemPrompt,
            input,
            maxTokens: Math.Max(512, Math.Min(_config.MaxTokens, 1024)),
            cancellationToken);

        content = OpenAiChatClient.StripJsonEnvelope(content);

        try
        {
            using var doc = JsonDocument.Parse(content);
            var assetType = (doc.RootElement.GetProperty("assetType").GetString() ?? "general").Trim().ToLowerInvariant();
            var canonical = doc.RootElement.GetProperty("canonicalQuery").GetString() ?? input;

            if (assetType is "xxx" or "nsfw" or "porn" or "erotica")
                assetType = "adult";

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
}
