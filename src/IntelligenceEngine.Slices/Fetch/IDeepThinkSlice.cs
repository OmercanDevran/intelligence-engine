using IntelligenceEngine.Slices.Fetch;

namespace IntelligenceEngine.Slices.Fetch;

/// <summary>
/// Orchestrating service for deep-think mode: iterative LLM reasoning with
/// gap detection, follow-up fetches, and confidence-based early exit.
/// </summary>
public interface IDeepThinkSlice
{
    /// <summary>
    /// Executes the deep-think pipeline for the given <paramref name="query"/>.
    /// Returns a <see cref="FetchResult"/> whose <c>Html</c> field contains
    /// a JSON string <c>{"synthesis":"...","confidence":...,"iterations":N}</c>.
    /// </summary>
    Task<FetchResult> ExecuteAsync(string query, CancellationToken ct = default);
}
