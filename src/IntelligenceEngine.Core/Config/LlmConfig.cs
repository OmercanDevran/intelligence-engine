namespace IntelligenceEngine.Core.Config;

/// <summary>
/// Configuration for any OpenAI-compatible LLM endpoint (Omniroute, OpenAI, Ollama, etc.).
/// </summary>
public sealed class LlmConfig
{
    /// <summary>
    /// Base URL of the OpenAI-compatible endpoint.
    /// Example: "http://127.0.0.1:20128/v1" for local Omniroute.
    /// </summary>
    public string BaseUrl { get; init; } = "http://127.0.0.1:20128/v1";

    /// <summary>
    /// Model ID to use. Example: "antigravity/gemini-4-hydrogen-sonar".
    /// </summary>
    public string Model { get; init; } = "antigravity/gemini-4-hydrogen-sonar";

    /// <summary>
    /// API key. Leave empty to read from OMNIROUTE_API_KEY environment variable.
    /// </summary>
    public string ApiKey { get; init; } = string.Empty;

    /// <summary>
    /// Maximum tokens for LLM responses.
    /// </summary>
    public int MaxTokens { get; init; } = 1024;

    /// <summary>Resolves the API key: config value → env var OMNIROUTE_API_KEY.</summary>
    public string ResolveApiKey() =>
        !string.IsNullOrWhiteSpace(ApiKey)
            ? ApiKey
            : Environment.GetEnvironmentVariable("OMNIROUTE_API_KEY") ?? string.Empty;
}
