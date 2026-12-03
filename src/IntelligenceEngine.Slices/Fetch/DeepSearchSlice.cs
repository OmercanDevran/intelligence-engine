using System.Text.Json;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Registry;
using IntelligenceEngine.Slices.Common;

namespace IntelligenceEngine.Slices.Fetch;

/// <summary>
/// Deep-search orchestrator: calls the LLM to generate sub-queries, fans out to
/// SearXNG in parallel, and aggregates + deduplicates the results.
/// Provider name: "deep-search".
/// </summary>
[SlicePlugin("deep-search", DisplayName = "Deep Search (LLM + Multi-Source)")]
public sealed class DeepSearchSlice : IDeepSearchSlice
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly LlmConfig _llmConfig;
    private readonly SearXngConfig _searxngConfig;
    private readonly SearchModeConfig _searchModeConfig;

    public DeepSearchSlice(
        IHttpClientFactory httpClientFactory,
        LlmConfig llmConfig,
        SearXngConfig searxngConfig,
        SearchModeConfig searchModeConfig)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _llmConfig = llmConfig ?? throw new ArgumentNullException(nameof(llmConfig));
        _searxngConfig = searxngConfig ?? throw new ArgumentNullException(nameof(searxngConfig));
        _searchModeConfig = searchModeConfig ?? throw new ArgumentNullException(nameof(searchModeConfig));
    }

    /// <inheritdoc />
    public async Task<FetchResult> ExecuteAsync(string query, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);

        // Step a: generate sub-queries via LLM
        var subQueries = await GenerateSubQueriesAsync(query, ct);

        // Limit to configured count (the LLM might return more or fewer)
        if (subQueries.Count == 0)
            subQueries = [query];

        var limitedSubQueries = subQueries
            .Take(_searchModeConfig.SubQueryCount)
            .ToList();

        // Step b: fan-out to SearXNG in parallel
        var tasks = limitedSubQueries
            .Select(sq => FetchSubQueryAsync(sq, ct))
            .ToList();

        var fetchResults = await Task.WhenAll(tasks);

        // Step c: aggregate and deduplicate by URL
        var allResults = new List<JsonElement>();
        var seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var fetchResult in fetchResults)
        {
            if (string.IsNullOrWhiteSpace(fetchResult.Html))
                continue;

            JsonDocument doc;
            try
            {
                doc = JsonDocument.Parse(fetchResult.Html);
            }
            catch (JsonException)
            {
                continue;
            }
            using (doc)
            {
                if (!doc.RootElement.TryGetProperty("results", out var resultsElem) ||
                    resultsElem.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var result in resultsElem.EnumerateArray())
                {
                    // Extract URL for deduplication
                    string? url = null;
                    if (result.TryGetProperty("url", out var urlElem))
                        url = urlElem.GetString();

                    if (url is null || seenUrls.Add(url))
                    {
                        // Clone the element so it survives after doc is disposed
                        allResults.Add(result.Clone());
                    }
                }
            }
        }

        // Build merged JSON
        var mergedJson = BuildMergedJson(allResults);

        return new FetchResult(
            Html: mergedJson,
            ResponseUrl: $"deep-search:{Uri.EscapeDataString(query)}",
            StatusCode: 200);
    }

    private async Task<List<string>> GenerateSubQueriesAsync(string query, CancellationToken ct)
    {
        var http = _httpClientFactory.CreateClient(nameof(DeepSearchSlice));

        var systemPrompt = $"""
            You are a search query generator. Given a user's search query, generate exactly {_searchModeConfig.SubQueryCount} diverse sub-queries that together cover the topic comprehensively.
            Respond ONLY with a valid JSON array of strings (no markdown fences, no explanation).
            Example: ["sub-query 1", "sub-query 2", "sub-query 3"]
            """;

        try
        {
            var content = await OpenAiChatClient.SendCompletionAsync(
                http,
                _llmConfig,
                systemPrompt,
                $"Generate {_searchModeConfig.SubQueryCount} sub-queries for: {query}",
                maxTokens: 512,
                ct);

            content = string.IsNullOrWhiteSpace(content)
                ? "[]"
                : OpenAiChatClient.StripJsonEnvelope(content, '[', ']');

            var subQueries = JsonSerializer.Deserialize<List<string>>(content) ?? [];
            return subQueries;
        }
        catch
        {
            // On any LLM failure, fall back to using the original query
            return [query];
        }
    }

    private async Task<FetchResult> FetchSubQueryAsync(string subQuery, CancellationToken ct)
    {
        var httpClient = _httpClientFactory.CreateClient($"{nameof(DeepSearchSlice)}_searxng");
        var searxngSlice = new SearXngFetchSlice(httpClient, _searxngConfig);
        var fetchConfig = new FetchSliceConfig(Url: subQuery, Provider: "searxng");
        try
        {
            return await searxngSlice.ExecuteAsync(fetchConfig, ct);
        }
        catch
        {
            return new FetchResult(Html: string.Empty, ResponseUrl: string.Empty, StatusCode: 0);
        }
    }

    private static string BuildMergedJson(List<JsonElement> results)
    {
        using var ms = new System.IO.MemoryStream();
        using var writer = new Utf8JsonWriter(ms);

        writer.WriteStartObject();
        writer.WriteStartArray("results");

        foreach (var result in results)
            result.WriteTo(writer);

        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Flush();

        return System.Text.Encoding.UTF8.GetString(ms.ToArray());
    }
}
