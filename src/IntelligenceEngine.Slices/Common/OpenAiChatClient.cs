using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using IntelligenceEngine.Core.Config;

namespace IntelligenceEngine.Slices.Common;

/// <summary>
/// Shared helper for OpenAI-compatible non-streaming chat completion calls across LLM slices.
/// </summary>
internal static class OpenAiChatClient
{
    public static async Task<string> SendCompletionAsync(
        HttpClient http,
        LlmConfig config,
        string systemPrompt,
        string userPrompt,
        int maxTokens,
        CancellationToken cancellationToken)
    {
        var request = new ChatRequest
        {
            Model = config.Model,
            MaxTokens = maxTokens,
            Stream = false,
            Messages =
            [
                new ChatMessage { Role = "system", Content = systemPrompt },
                new ChatMessage { Role = "user", Content = userPrompt }
            ]
        };

        using var req = new HttpRequestMessage(
            HttpMethod.Post,
            $"{config.BaseUrl.TrimEnd('/')}/chat/completions")
        {
            Content = JsonContent.Create(request)
        };

        var apiKey = config.ResolveApiKey();
        if (!string.IsNullOrWhiteSpace(apiKey))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        using var response = await http.SendAsync(req, cancellationToken);
        response.EnsureSuccessStatusCode();

        var completion = await response.Content.ReadFromJsonAsync<ChatCompletion>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Empty response from LLM");

        return completion.Choices.FirstOrDefault()?.Message.Content?.Trim() ?? string.Empty;
    }

    public static string StripJsonEnvelope(string content, char openChar = '{', char closeChar = '}')
    {
        var trimmed = content.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
            return trimmed;

        var start = trimmed.IndexOf(openChar);
        var end = trimmed.LastIndexOf(closeChar);
        return start >= 0 && end > start ? trimmed[start..(end + 1)] : trimmed;
    }

    private sealed record ChatRequest
    {
        [JsonPropertyName("model")] public string Model { get; init; } = string.Empty;
        [JsonPropertyName("messages")] public List<ChatMessage> Messages { get; init; } = [];
        [JsonPropertyName("max_tokens")] public int MaxTokens { get; init; } = 1024;
        [JsonPropertyName("stream")] public bool Stream { get; init; } = false;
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
