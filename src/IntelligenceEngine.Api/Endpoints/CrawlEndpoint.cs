using IntelligenceEngine.Core.Models;
using IntelligenceEngine.Pipeline;
using Microsoft.AspNetCore.Mvc;

namespace IntelligenceEngine.Api.Endpoints;

/// <summary>
/// Request payload for POST /crawl.
/// </summary>
public sealed record CrawlRequest(string Query, object? Config = null);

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
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Query))
                return Results.BadRequest(new { error = "query is required" });

            var asset = await pipeline.RunAsync(request.Query, ct);
            return Results.Ok(asset);
        })
        .WithName("PostCrawl")
        .WithSummary("Crawl a query and return an ingested Asset")
        .WithTags("Crawl")
        .Produces<Asset>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        return app;
    }
}
