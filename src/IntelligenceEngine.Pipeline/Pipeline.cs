using System.Text.Json;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Models;
using IntelligenceEngine.Slices.Bypass;
using IntelligenceEngine.Slices.Enrich;
using IntelligenceEngine.Slices.Extract;
using IntelligenceEngine.Slices.Fetch;
using IntelligenceEngine.Slices.Intent;
using IntelligenceEngine.Slices.Store;

namespace IntelligenceEngine.Pipeline;

/// <summary>
/// Runs all configured pipeline stages in order and returns a fully-populated <see cref="Asset"/>.
/// </summary>
public sealed class Pipeline : IPipeline
{
    private readonly EngineConfig _config;
    private readonly IIntentSlice _intentSlice;
    private readonly IFetchSlice _fetchSlice;
    private readonly IBypassSlice _bypassSlice;
    private readonly IExtractSlice _extractSlice;
    private readonly IEnrichSlice _enrichSlice;
    private readonly IStoreSlice _storeSlice;

    public Pipeline(
        EngineConfig config,
        IIntentSlice intentSlice,
        IFetchSlice fetchSlice,
        IBypassSlice bypassSlice,
        IExtractSlice extractSlice,
        IEnrichSlice enrichSlice,
        IStoreSlice storeSlice)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _intentSlice = intentSlice ?? throw new ArgumentNullException(nameof(intentSlice));
        _fetchSlice = fetchSlice ?? throw new ArgumentNullException(nameof(fetchSlice));
        _bypassSlice = bypassSlice ?? throw new ArgumentNullException(nameof(bypassSlice));
        _extractSlice = extractSlice ?? throw new ArgumentNullException(nameof(extractSlice));
        _enrichSlice = enrichSlice ?? throw new ArgumentNullException(nameof(enrichSlice));
        _storeSlice = storeSlice ?? throw new ArgumentNullException(nameof(storeSlice));
    }

    /// <inheritdoc />
    public async Task<Asset> RunAsync(string query, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);

        var context = new PipelineContext
        {
            Config = _config,
            CancellationToken = cancellationToken
        };

        // Track intermediate results
        IntentResult? intentResult = null;
        FetchResult? fetchResult = null;
        BypassResult? bypassResult = null;
        ExtractResult? extractResult = null;
        Asset asset = new Asset { Provider = "pipeline", ExternalId = query };

        // Run stages in configured order
        foreach (var stage in _config.Pipeline)
        {
            switch (stage.ToLowerInvariant())
            {
                case "intent":
                    intentResult = await _intentSlice.ExecuteAsync(query, cancellationToken);
                    context.Items["intent"] = intentResult;
                    // Rebuild asset with detected type
                    asset = asset with { AssetType = intentResult.AssetType };
                    break;

                case "fetch":
                    var canonicalQuery = intentResult?.CanonicalQuery ?? query;
                    var fetchUrl = string.Equals(_config.FetchProvider, "searxng", StringComparison.OrdinalIgnoreCase)
                        ? canonicalQuery                      // SearXngFetchSlice builds the URL internally
                        : BuildSearchUrl(canonicalQuery);     // other providers expect a full URL
                    var fetchConfig = new FetchSliceConfig(
                        Url: fetchUrl,
                        Provider: _config.FetchProvider);
                    fetchResult = await _fetchSlice.ExecuteAsync(fetchConfig, cancellationToken);
                    context.Items["fetch"] = fetchResult;
                    break;

                case "bypass":
                    if (fetchResult is null)
                        throw new InvalidOperationException("'bypass' stage requires 'fetch' to run first.");
                    var bypassConfig = new BypassSliceConfig(Provider: _config.BypassProvider);
                    bypassResult = await _bypassSlice.ExecuteAsync((bypassConfig, fetchResult), cancellationToken);
                    context.Items["bypass"] = bypassResult;
                    break;

                case "extract":
                    var htmlContent = bypassResult?.Html ?? fetchResult?.Html ?? string.Empty;
                    extractResult = await _extractSlice.ExecuteAsync(htmlContent, cancellationToken);
                    context.Items["extract"] = extractResult;
                    // Map all extracted fields into the asset
                    if (extractResult?.Data is not null)
                    {
                        var root = extractResult.Data.RootElement;

                        if (root.TryGetProperty("title", out var titleElem) && titleElem.GetString() is { } extractedTitle && !string.IsNullOrWhiteSpace(extractedTitle))
                            asset = asset with { Title = extractedTitle };

                        if (root.TryGetProperty("summary", out var summaryElem) && summaryElem.GetString() is { } summary && !string.IsNullOrWhiteSpace(summary))
                            asset = asset with { Description = summary };

                        if (root.TryGetProperty("type", out var typeElem) && typeElem.GetString() is { } extractedType && !string.IsNullOrWhiteSpace(extractedType) && string.IsNullOrWhiteSpace(asset.AssetType))
                            asset = asset with { AssetType = extractedType };

                        // Store the full LLM-extracted JSON as raw metadata
                        asset = asset with { RawMetadata = extractResult.Data };
                    }
                    break;

                case "enrich":
                    // Skip enrich stub if LLM already extracted rich data
                    if (extractResult?.Data is not null && extractResult.Data.RootElement.TryGetProperty("facts", out var factsCheck) && factsCheck.ValueKind == JsonValueKind.Object)
                    {
                        // Use extract data as enrichments too — avoids stub override
                        asset = asset with { Enrichments = extractResult.Data };
                        context.Items["enrich"] = "skipped-using-extract";
                    }
                    else
                    {
                        var enrichResult = await _enrichSlice.ExecuteAsync(asset, cancellationToken);
                        context.Items["enrich"] = enrichResult;
                        asset = asset with { Enrichments = enrichResult.Data };
                    }
                    break;

                case "store":
                    var storeResult = await _storeSlice.ExecuteAsync(asset, cancellationToken);
                    context.Items["store"] = storeResult;
                    asset = storeResult.Asset;
                    break;

                default:
                    // Unknown stage — skip silently
                    break;
            }
        }

        return asset;
    }

    private static string BuildSearchUrl(string query)
        => $"https://www.google.com/search?q={Uri.EscapeDataString(query)}";
}
