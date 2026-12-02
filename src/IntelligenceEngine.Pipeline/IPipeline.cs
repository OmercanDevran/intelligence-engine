using IntelligenceEngine.Core.Models;

namespace IntelligenceEngine.Pipeline;

/// <summary>
/// A configured pipeline that can process queries and produce assets.
/// </summary>
public interface IPipeline
{
    /// <summary>
    /// Executes all pipeline stages in order for the given <paramref name="query"/>
    /// and returns the fully-populated <see cref="Asset"/>.
    /// </summary>
    /// <param name="query">The natural-language query to process.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    /// <returns>A non-null <see cref="Asset"/> with <c>AssetType</c> set.</returns>
    Task<Asset> RunAsync(string query, CancellationToken cancellationToken = default);
}
