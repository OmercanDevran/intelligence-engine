namespace IntelligenceEngine.Slices.Fetch;

/// <summary>
/// Orchestrating service for deep-search mode: generates sub-queries via LLM,
/// fans out to SearXNG, and aggregates the results.
/// </summary>
public interface IDeepSearchSlice
{
    /// <summary>
    /// Executes the deep-search pipeline for the given <paramref name="query"/>.
    /// Returns a single <see cref="FetchResult"/> whose <c>Html</c> field contains
    /// a merged JSON <c>{"results":[...]}</c> string with deduplicated entries.
    /// </summary>
    Task<FetchResult> ExecuteAsync(string query, CancellationToken ct = default);
}
