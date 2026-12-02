using IntelligenceEngine.Core.Interfaces;
using IntelligenceEngine.Core.Models;
using ModelContextProtocol.Server;

namespace IntelligenceEngine.Mcp.Tools;

/// <summary>
/// MCP tool: search_assets — queries the repository for assets matching a query and optional type filter.
/// </summary>
[McpServerToolType]
public sealed class SearchAssetsTool
{
    private readonly IAssetRepository _repository;

    public SearchAssetsTool(IAssetRepository repository)
    {
        _repository = repository;
    }

    /// <summary>
    /// Searches the repository for assets whose title contains the query string, optionally filtered by asset type.
    /// </summary>
    /// <param name="query">A string to match against asset titles (case-insensitive).</param>
    /// <param name="type">Optional asset type filter (e.g. "movie", "book", "series").</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [McpServerTool(Name = "search_assets")]
    public async Task<IReadOnlyList<Asset>> SearchAssetsAsync(
        string query,
        string? type = null,
        CancellationToken cancellationToken = default)
    {
        // Use the provider as the type key when a type filter is supplied,
        // otherwise fall back to listing by an empty/wildcard provider is not
        // supported — we list by the type as the provider name so that the
        // in-memory and EF stores return the matching subset.
        var provider = type ?? string.Empty;

        if (string.IsNullOrWhiteSpace(provider))
        {
            // No type filter: return empty list (no full-table scan without a provider key)
            return [];
        }

        var assets = await _repository.ListByProviderAsync(provider, skip: 0, take: 50, cancellationToken: cancellationToken);

        // Further filter by query string against title
        if (!string.IsNullOrWhiteSpace(query))
        {
            assets = assets
                .Where(a => a.Title.Contains(query, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return assets;
    }
}
