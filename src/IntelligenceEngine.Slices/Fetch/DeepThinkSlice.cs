using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Registry;

namespace IntelligenceEngine.Slices.Fetch;

/// <summary>
/// Deep-think orchestrator: iterative LLM reasoning with gap detection,
/// follow-up SearXNG fetches, and confidence-based early exit.
/// Provider name: "deep-think".
/// </summary>
[SlicePlugin("deep-think", DisplayName = "Deep Think (Iterative LLM Reasoning)")]
public sealed class DeepThinkSlice : IDeepThinkSlice
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly LlmConfig _llmConfig;
    private readonly SearXngConfig _searxngConfig;
    private readonly DeepThinkConfig _deepThinkConfig;

    public DeepThinkSlice(
        IHttpClientFactory httpClientFactory,
        LlmConfig llmConfig,
        SearXngConfig searxngConfig,
        DeepThinkConfig deepThinkConfig)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _llmConfig = llmConfig ?? throw new ArgumentNullException(nameof(llmConfig));
        _searxngConfig = searxngConfig ?? throw new ArgumentNullException(nameof(searxngConfig));
        _deepThinkConfig = deepThinkConfig ?? throw new ArgumentNullException(nameof(deepThinkConfig));
    }

    /// <inheritdoc />
    public async Task<FetchResult> ExecuteAsync(string query, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);

        var context = new List<string>();
        int iterations = 0;
        double lastConfidence = 0.0;

        for (int i = 0; i < _deepThinkConfig.MaxIterations; i++)
        {
            iterations = i + 1;

            // Step 1: Ask LLM to reason about the query given current context
            var reasoningResult = await ReasonAsync(query, context, ct);
            lastConfidence = reasoningResult.Confidence;

            // Step 2: Early exit if confidence is high enough
            if (reasoningResult.Confidence >= _deepThinkConfig.ConfidenceThreshold)
                break;

            // Step 3: For each gap, fetch more information from SearXNG
            foreach (var gap in reasoningResult.Gaps)
            {
                if (string.IsNullOrWhiteSpace(gap))
                    continue;

                var gapResults = await FetchGapAsync(gap, ct);
                if (!string.IsNullOrWhiteSpace(gapResults))
                    context.Add(gapResults);
            }
        }

        // Step 4: Synthesize final answer
        var synthesis = await SynthesizeAsync(query, context, ct);

        var resultJson = JsonSerializer.Serialize(new
        {
            synthesis,
            confidence = lastConfidence,
            iterations
        });

        return new FetchResult(
            Html: resultJson,
            ResponseUrl: $"deep-think:{Uri.EscapeDataString(query)}",
            StatusCode: 200);
    }

    private async Task<ReasoningResult> ReasonAsync(string query, List<string> context, CancellationToken ct)
    {
        var http = _httpClientFactory.CreateClient(nameof(DeepThinkSlice));

        var contextText = context.Count > 0
            ? "\n\nAdditional context gathered so far:\n" + string.Join("\n---\n", context)
            : string.Empty;

        var systemPrompt = """
            You are an expert reasoning assistant. Given a query, reason about it and identify any gaps in your knowledge.
            Respond ONLY with a valid JSON object (no markdown fences, no explanation) in this exact format:
            {"answer": "your reasoning here", "gaps": ["gap 1", "gap 2"], "confidence": 0.0}
            Where confidence is a number between 0.0 and 1.0 indicating how confident you are in your answer.
            Use an empty array for gaps if you have none.
            """;

        var userMessage = $"Query: {query}{contextText}";

        var request = new ChatRequest
        {
            Model = _llmConfig.Model,
            MaxTokens = 1024,
            Messages =
            [
                new() { Role = "system", Content = systemPrompt },
                new() { Role = "user", Content = userMessage }
            ]
        };

        try
        {
            using var req = new HttpRequestMessage(
                HttpMethod.Post,
                $"{_llmConfig.BaseUrl.TrimEnd('/')}/chat/completions")
            {
                Content = JsonContent.Create(request)
            };

            var apiKey = _llmConfig.ResolveApiKey();
            if (!string.IsNullOrWhiteSpace(apiKey))
                req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);

            var response = await http.SendAsync(req, ct);
            response.EnsureSuccessStatusCode();

            var completion = await response.Content.ReadFromJsonAsync<ChatCompletion>(cancellationToken: ct)
                ?? throw new InvalidOperationException("Empty response from LLM");

            var content = completion.Choices[0].Message.Content?.Trim() ?? "{}";

            // Strip markdown code fences if present
            if (content.StartsWith("```"))
            {
                var start = content.IndexOf('{');
                var end = content.LastIndexOf('}');
                if (start >= 0 && end > start)
                    content = content[start..(end + 1)];
            }

            var result = JsonSerializer.Deserialize<ReasoningResult>(content) ?? new ReasoningResult();
            return result;
        }
        catch
        {
            return new ReasoningResult { Answer = string.Empty, Gaps = [], Confidence = 0.0 };
        }
    }

    private async Task<string> FetchGapAsync(string gap, CancellationToken ct)
    {
        try
        {
            var httpClient = _httpClientFactory.CreateClient($"{nameof(DeepThinkSlice)}_searxng");
            var searxngSlice = new SearXngFetchSlice(httpClient, _searxngConfig);
            var fetchConfig = new FetchSliceConfig(Url: gap, Provider: "searxng");
            var result = await searxngSlice.ExecuteAsync(fetchConfig, ct);
            return result.Html;
        }
        catch
        {
            return string.Empty;
        }
    }

    private async Task<string> SynthesizeAsync(string query, List<string> context, CancellationToken ct)
    {
        var http = _httpClientFactory.CreateClient(nameof(DeepThinkSlice));

        var contextText = context.Count > 0
            ? "\n\nContext gathered:\n" + string.Join("\n---\n", context)
            : string.Empty;

        var systemPrompt = """
            You are an expert synthesis assistant. Given a query and all gathered context, produce a concise, accurate final answer.
            Respond with just the synthesized answer text (no JSON, no markdown fences).
            """;

        var userMessage = $"Query: {query}{contextText}";

        var request = new ChatRequest
        {
            Model = _llmConfig.Model,
            MaxTokens = 1024,
            Messages =
            [
                new() { Role = "system", Content = systemPrompt },
                new() { Role = "user", Content = userMessage }
            ]
        };

        try
        {
            using var req = new HttpRequestMessage(
                HttpMethod.Post,
                $"{_llmConfig.BaseUrl.TrimEnd('/')}/chat/completions")
            {
                Content = JsonContent.Create(request)
            };

            var apiKey = _llmConfig.ResolveApiKey();
            if (!string.IsNullOrWhiteSpace(apiKey))
                req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);

            var response = await http.SendAsync(req, ct);
            response.EnsureSuccessStatusCode();

            var completion = await response.Content.ReadFromJsonAsync<ChatCompletion>(cancellationToken: ct)
                ?? throw new InvalidOperationException("Empty response from LLM");

            return completion.Choices[0].Message.Content?.Trim() ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    // ── Private DTOs ─────────────────────────────────────────────────────────

    private sealed class ReasoningResult
    {
        [JsonPropertyName("answer")] public string Answer { get; init; } = string.Empty;
        [JsonPropertyName("gaps")] public List<string> Gaps { get; init; } = [];
        [JsonPropertyName("confidence")] public double Confidence { get; init; } = 0.0;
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
