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

        // GET /assets?query=&type=
        app.MapGet("/assets", async (
            string? query,
            string? type,
            IAssetRepository repo,
            CancellationToken ct) =>
        {
            // Use provider as a rough grouping key; list all if no filter
            // IAssetRepository.ListByProviderAsync is provider-scoped;
            // we expose a simple search by listing across known providers.
            var provider = query ?? type ?? string.Empty;
            var assets = await repo.ListByProviderAsync(provider, skip: 0, take: 100, ct);
            return Results.Ok(assets);
        })
        .WithName("ListAssets")
        .WithSummary("List assets, optionally filtered by query or type")
        .WithTags("Assets")
        .Produces<IReadOnlyList<Asset>>(StatusCodes.Status200OK);

        return app;
    }
}
