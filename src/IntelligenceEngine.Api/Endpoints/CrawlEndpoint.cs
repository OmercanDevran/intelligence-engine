using IntelligenceEngine.Core.Interfaces;
using IntelligenceEngine.Core.Models;
using IntelligenceEngine.Pipeline;
using Microsoft.AspNetCore.Mvc;

namespace IntelligenceEngine.Api.Endpoints;

/// <summary>
/// Request payload for POST /crawl.
/// </summary>
public sealed record CrawlRequest(string Query, object? Config = null, bool? Nsfw = null);

/// <summary>
/// Minimal API endpoints for the /crawl route.
/// </summary>
public static class CrawlEndpoint
{
    public static IEndpointRouteBuilder MapCrawlEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/crawl", async (
            [FromBody] CrawlRequest request,
            IPipeline pipeline,
            IAssetRepository repository,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Query))
                return Results.BadRequest(new { error = "query is required" });

            var asset = await pipeline.RunAsync(request.Query, ct);

            if (request.Nsfw == true ||
                string.Equals(asset.AssetType, "xxx", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(asset.AssetType, "nsfw", StringComparison.OrdinalIgnoreCase))
            {
                asset = asset with { AssetType = "adult" };
            }

            // Ensure the asset is persisted via the DI-registered repository so that
            // subsequent GET /assets/{id} requests can find it regardless of which
            // store slice the pipeline used internally.
            var saved = await repository.UpsertAsync(asset, ct);
            return Results.Ok(saved);
        })
        .WithName("PostCrawl")
        .WithSummary("Crawl a query and return an ingested Asset")
        .WithTags("Crawl")
        .Produces<Asset>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        return app;
    }
}
