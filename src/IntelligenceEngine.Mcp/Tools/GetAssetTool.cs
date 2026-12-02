using IntelligenceEngine.Core.Interfaces;
using IntelligenceEngine.Core.Models;
using ModelContextProtocol.Server;

namespace IntelligenceEngine.Mcp.Tools;

/// <summary>
/// MCP tool: get_asset — fetches a single Asset by its ID from the repository.
/// </summary>
[McpServerToolType]
public sealed class GetAssetTool
{
    private readonly IAssetRepository _repository;

    public GetAssetTool(IAssetRepository repository)
    {
        _repository = repository;
    }

    /// <summary>
    /// Fetches an asset by its unique identifier. Returns null if not found.
    /// </summary>
    /// <param name="id">The asset's GUID identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [McpServerTool(Name = "get_asset")]
    public async Task<Asset?> GetAssetAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(id, out var guid))
        {
            return null;
        }

        return await _repository.GetByIdAsync(guid, cancellationToken);
    }
}
