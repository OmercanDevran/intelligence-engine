using IntelligenceEngine.Core.Interfaces;
using IntelligenceEngine.Core.Models;

namespace IntelligenceEngine.Api.Endpoints;

/// <summary>
/// Minimal API endpoints for the /assets routes.
/// </summary>
public static class AssetsEndpoint
{
    public static IEndpointRouteBuilder MapAssetsEndpoints(this IEndpointRouteBuilder app)
    {
        // GET /assets/{id}
        app.MapGet("/assets/{id:guid}", async (
            Guid id,
            IAssetRepository repo,
            CancellationToken ct) =>
        {
            var asset = await repo.GetByIdAsync(id, ct);
            return asset is null ? Results.NotFound() : Results.Ok(asset);
        })
        .WithName("GetAssetById")
        .WithSummary("Get an asset by its unique identifier")
        .WithTags("Assets")
        .Produces<Asset>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // GET /assets?query=&type=&skip=&take=
        // `type` filters by provider or assetType name; `query` performs a case-insensitive
        // text search over title, description, externalId, and assetType.
        app.MapGet("/assets", async (
            string? query,
            string? type,
            int? skip,
            int? take,
            IAssetRepository repo,
            CancellationToken ct) =>
        {
            var provider = type ?? string.Empty;
            var offset = Math.Max(0, skip ?? 0);
            var limit = Math.Clamp(take ?? 100, 1, 200);
            var assets = await repo.ListByProviderAsync(provider, skip: offset, take: limit, ct);

            if (!string.IsNullOrWhiteSpace(query))
            {
                var q = query.Trim();
                assets = assets
                    .Where(a =>
                        a.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        (a.Description != null && a.Description.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                        a.ExternalId.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        a.AssetType.Contains(q, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            return Results.Ok(assets);
        })
        .WithName("ListAssets")
        .WithSummary("List assets, optionally filtered by query or type")
        .WithTags("Assets")
        .Produces<IReadOnlyList<Asset>>(StatusCodes.Status200OK);

        return app;
    }
}
