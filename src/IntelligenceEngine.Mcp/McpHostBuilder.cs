using IntelligenceEngine.Core.Interfaces;
using IntelligenceEngine.Mcp.Tools;
using IntelligenceEngine.Pipeline;
using IntelligenceEngine.Slices.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace IntelligenceEngine.Mcp;

/// <summary>
/// Builds and configures the MCP host with pipeline and repository services,
/// as well as the three MCP tools: crawl_asset, get_asset, and search_assets.
/// </summary>
public static class McpHostBuilder
{
    /// <summary>
    /// Creates a configured <see cref="IHostBuilder"/> with all MCP server services registered.
    /// </summary>
    public static IHostBuilder Create(string[] args)
    {
        return Host.CreateDefaultBuilder(args)
            .ConfigureServices((context, services) =>
            {
                // Register the intelligence pipeline (SliceRegistry + PipelineBuilder)
                services.AddIntelligencePipeline();

                // Register HTTP client factory (required by some slices)
                services.AddHttpClient();

                // Register EF Core DbContext (InMemory) and asset repository
                services.AddDbContext<AssetDbContext>(opts =>
                    opts.UseInMemoryDatabase("mcp-intelligence"));
                services.AddScoped<IAssetRepository, EfAssetRepository>();

                // Register MCP server with stdio transport and tool types
                services.AddMcpServer()
                    .WithStdioServerTransport()
                    .WithTools<CrawlAssetTool>()
                    .WithTools<GetAssetTool>()
                    .WithTools<SearchAssetsTool>();
            });
    }
}
