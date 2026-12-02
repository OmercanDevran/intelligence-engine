using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Interfaces;
using IntelligenceEngine.Core.Models;
using IntelligenceEngine.Pipeline;
using ModelContextProtocol.Server;

namespace IntelligenceEngine.Mcp.Tools;

/// <summary>
/// MCP tool: crawl_asset — builds and runs the intelligence pipeline for a query.
/// </summary>
[McpServerToolType]
public sealed class CrawlAssetTool
{
    private readonly IPipelineBuilder _pipelineBuilder;

    public CrawlAssetTool(IPipelineBuilder pipelineBuilder)
    {
        _pipelineBuilder = pipelineBuilder;
    }

    /// <summary>
    /// Crawls a URL or query through the full intelligence pipeline and returns a populated Asset.
    /// </summary>
    /// <param name="query">The URL or natural-language query to crawl.</param>
    /// <param name="config">Optional engine configuration overrides.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [McpServerTool(Name = "crawl_asset")]
    public async Task<Asset> CrawlAssetAsync(
        string query,
        EngineConfig? config = null,
        CancellationToken cancellationToken = default)
    {
        var effectiveConfig = config ?? new EngineConfig();
        var pipeline = _pipelineBuilder.Build(effectiveConfig);
        return await pipeline.RunAsync(query, cancellationToken);
    }
}
