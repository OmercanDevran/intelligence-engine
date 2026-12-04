using System.Text.Json;
using System.Text.RegularExpressions;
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
    private readonly CrawlConfig _crawlConfig;
    private readonly FetchConfig _fetchConfig;
    private readonly IIntentSlice _intentSlice;
    private readonly IFetchSlice _fetchSlice;
    private readonly IBypassSlice _bypassSlice;
    private readonly IExtractSlice _extractSlice;
    private readonly IEnrichSlice _enrichSlice;
    private readonly IStoreSlice _storeSlice;
    private readonly IDeepSearchSlice? _deepSearchSlice;
    private readonly IDeepThinkSlice? _deepThinkSlice;
    private readonly IFetchSlice _pageFetchSlice;

    private static readonly Random _rng = new();

    // Per-domain last-fetch timestamps for rate limiting
    private readonly Dictionary<string, DateTimeOffset> _lastFetchByDomain = new(StringComparer.OrdinalIgnoreCase);

    // Reusable HTML→Markdown converter (avoids allocating a new instance per BFS page)
    private static readonly HtmlToMarkdownExtractSlice _htmlToMarkdown = new();

    // Regex to extract absolute http(s) hrefs from HTML
    private static readonly Regex HrefRegex = new(
        @"href\s*=\s*[""'](https?://[^""'>\s]+)[""']",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public Pipeline(
        EngineConfig config,
        CrawlConfig crawlConfig,
        FetchConfig fetchConfig,
        IIntentSlice intentSlice,
        IFetchSlice fetchSlice,
        IBypassSlice bypassSlice,
        IExtractSlice extractSlice,
        IEnrichSlice enrichSlice,
        IStoreSlice storeSlice,
        IDeepSearchSlice? deepSearchSlice = null,
        IDeepThinkSlice? deepThinkSlice = null,
        IFetchSlice? pageFetchSlice = null)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _crawlConfig = crawlConfig ?? throw new ArgumentNullException(nameof(crawlConfig));
        _fetchConfig = fetchConfig ?? throw new ArgumentNullException(nameof(fetchConfig));
        _intentSlice = intentSlice ?? throw new ArgumentNullException(nameof(intentSlice));
        _fetchSlice = fetchSlice ?? throw new ArgumentNullException(nameof(fetchSlice));
        _bypassSlice = bypassSlice ?? throw new ArgumentNullException(nameof(bypassSlice));
        _extractSlice = extractSlice ?? throw new ArgumentNullException(nameof(extractSlice));
        _enrichSlice = enrichSlice ?? throw new ArgumentNullException(nameof(enrichSlice));
        _storeSlice = storeSlice ?? throw new ArgumentNullException(nameof(storeSlice));
        _deepSearchSlice = deepSearchSlice;
        _deepThinkSlice = deepThinkSlice;
        _pageFetchSlice = pageFetchSlice ?? _fetchSlice;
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
        var shouldStore = false;
        Asset asset = new Asset { Provider = "pipeline", ExternalId = query };

        // Run stages in configured order (store deferred until after BFS crawl when MaxDepth >= 1)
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
                    var isDeepSearch = string.Equals(_config.FetchProvider, "deep-search", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(_config.SearchMode.Mode, "deep-search", StringComparison.OrdinalIgnoreCase);
                    var isDeepThink = string.Equals(_config.FetchProvider, "deep-think", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(_config.SearchMode.Mode, "deep-think", StringComparison.OrdinalIgnoreCase);

                    if (isDeepThink && _deepThinkSlice is not null)
                    {
                        fetchResult = await _deepThinkSlice.ExecuteAsync(canonicalQuery, cancellationToken);
                    }
                    else if (isDeepSearch && _deepSearchSlice is not null)
                    {
                        fetchResult = await _deepSearchSlice.ExecuteAsync(canonicalQuery, cancellationToken);
                    }
                    else
                    {
                        var fetchUrl = string.Equals(_config.FetchProvider, "searxng", StringComparison.OrdinalIgnoreCase)
                            ? canonicalQuery                      // SearXngFetchSlice builds the URL internally
                            : BuildSearchUrl(canonicalQuery);     // other providers expect a full URL
                        var fetchConfig = new FetchSliceConfig(
                            Url: fetchUrl,
                            Provider: _config.FetchProvider);
                        fetchResult = await _fetchSlice.ExecuteAsync(fetchConfig, cancellationToken);
                    }
                    context.Items["fetch"] = fetchResult;
                    break;

                case "bypass":
                    if (fetchResult is null)
                        throw new InvalidOperationException("'bypass' stage requires 'fetch' to run first.");
                    var bypassConfig = !string.Equals(_config.CaptchaProvider, "none", StringComparison.OrdinalIgnoreCase)
                        ? new BypassSliceConfig(Provider: _config.BypassProvider, EndpointUrl: _config.Captcha.EndpointUrl)
                        : new BypassSliceConfig(Provider: _config.BypassProvider);
                    bypassResult = await _bypassSlice.ExecuteAsync((bypassConfig, fetchResult), cancellationToken);
                    context.Items["bypass"] = bypassResult;
                    break;

                case "extract":
                    var rawContent = bypassResult?.Html ?? fetchResult?.Html ?? string.Empty;
                    var extractQueryContext = intentResult?.CanonicalQuery ?? query;
                    var htmlContent = await PrepareExtractInputAsync(rawContent, extractQueryContext, cancellationToken);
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

                        if (root.TryGetProperty("type", out var typeElem) &&
                            typeElem.GetString() is { } extractedType &&
                            !string.IsNullOrWhiteSpace(extractedType))
                        {
                            var normType = extractedType.Trim().ToLowerInvariant();
                            if (normType is "xxx" or "nsfw" or "porn" or "erotica")
                                normType = "adult";

                            if (normType == "adult" ||
                                string.IsNullOrWhiteSpace(asset.AssetType) ||
                                string.Equals(asset.AssetType, "general", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(asset.AssetType, "unknown", StringComparison.OrdinalIgnoreCase))
                            {
                                asset = asset with { AssetType = normType };
                            }
                        }

                        if (root.TryGetProperty("isAdult", out var isAdultElem) &&
                            isAdultElem.ValueKind == JsonValueKind.True)
                        {
                            asset = asset with { AssetType = "adult" };
                        }

                        // Store the full LLM-extracted JSON as raw metadata
                        asset = asset with { RawMetadata = extractResult.Data };
                    }

                    var (media, links) = ExtractMediaAndLinks(asset.Id, rawContent, extractResult, extractQueryContext);
                    if (media.Count > 0 || links.Count > 0)
                    {
                        asset = asset with
                        {
                            Media = media.Count > 0 ? media : asset.Media,
                            Links = links.Count > 0 ? links : asset.Links
                        };
                    }

                    if (string.IsNullOrWhiteSpace(asset.Description) &&
                        TryGetFirstSearchSnippet(rawContent, out var fallbackSnippet))
                    {
                        asset = asset with { Description = fallbackSnippet };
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
                    shouldStore = true;
                    if (_crawlConfig.MaxDepth < 1)
                    {
                        if (string.IsNullOrWhiteSpace(asset.Title))
                            asset = asset with { Title = intentResult?.CanonicalQuery ?? query };
                        var storeResult = await _storeSlice.ExecuteAsync(asset, cancellationToken);
                        context.Items["store"] = storeResult;
                        asset = storeResult.Asset;
                    }
                    break;

                default:
                    // Unknown stage — skip silently
                    break;
            }
        }

        // ── BFS link-following ────────────────────────────────────────────────
        if (_crawlConfig.MaxDepth >= 1 && fetchResult is not null)
        {
            var seedHtml = bypassResult?.Html ?? fetchResult.Html;
            var seedUrl = UrlNormalizer.Normalize(bypassResult?.ResponseUrl ?? fetchResult.ResponseUrl);

            // All URLs fetched (seed + BFS), in order, for SourceRecord building
            var fetchedUrls = new List<string> { seedUrl };
            var mediaAcc = asset.Media.ToList();
            var linkAcc = asset.Links.ToList();
            var seenMediaUrls = new HashSet<string>(mediaAcc.Select(m => m.Url), StringComparer.OrdinalIgnoreCase);
            var seenLinkUrls = new HashSet<string>(linkAcc.Select(l => l.Href), StringComparer.OrdinalIgnoreCase);

            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { seedUrl };
            var frontierQueryContext = intentResult?.CanonicalQuery ?? query;
            var currentFrontier = ExtractLinks(seedHtml, _crawlConfig.FollowDomains, frontierQueryContext)
                .Select(UrlNormalizer.Normalize)
                .ToList();
            int totalFetched = 1; // seed already counted

            for (int depth = 1; depth <= _crawlConfig.MaxDepth; depth++)
            {
                if (currentFrontier.Count == 0 || totalFetched >= _crawlConfig.MaxTotalUrls)
                    break;

                var nextFrontier = new List<string>();
                int depthCount = 0;

                foreach (var url in currentFrontier)
                {
                    if (visited.Contains(url))
                        continue;
                    if (depthCount >= _crawlConfig.MaxUrlsPerDepth)
                        break;
                    if (totalFetched >= _crawlConfig.MaxTotalUrls)
                        break;

                    visited.Add(url);
                    depthCount++;
                    totalFetched++;

                    // Jittered delay between BFS fetch requests
                    if (_fetchConfig.MaxDelayMs > 0)
                    {
                        var min = Math.Max(0, _fetchConfig.MinDelayMs);
                        var max = Math.Max(min, _fetchConfig.MaxDelayMs);
                        var delayMs = _rng.Next(min, max + 1);
                        if (delayMs > 0)
                            await Task.Delay(delayMs, cancellationToken);
                    }

                    // Per-domain rate limiting
                    if (_fetchConfig.PerDomainRateLimitMs > 0 && Uri.TryCreate(url, UriKind.Absolute, out var uriForDomain))
                    {
                        var host = uriForDomain.Host;
                        if (_lastFetchByDomain.TryGetValue(host, out var lastFetch))
                        {
                            var elapsed = DateTimeOffset.UtcNow - lastFetch;
                            var wait = TimeSpan.FromMilliseconds(_fetchConfig.PerDomainRateLimitMs) - elapsed;
                            if (wait > TimeSpan.Zero)
                                await Task.Delay(wait, cancellationToken);
                        }
                        _lastFetchByDomain[host] = DateTimeOffset.UtcNow;
                    }

                    FetchResult? bfsFetch = null;
                    try
                    {
                        using var pageCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                        pageCts.CancelAfter(TimeSpan.FromSeconds(8));
                        var bfsFetchConfig = new FetchSliceConfig(Url: url, Provider: _pageFetchSlice == _fetchSlice ? _config.FetchProvider : "http-direct");
                        bfsFetch = await _pageFetchSlice.ExecuteAsync(bfsFetchConfig, pageCts.Token);
                    }
                    catch
                    {
                        // Skip URLs that fail to fetch
                        continue;
                    }

                    fetchedUrls.Add(UrlNormalizer.Normalize(bfsFetch.ResponseUrl));

                    // Run bypass + extract on each BFS page and merge into asset
                    BypassResult? bfsBypass = null;
                    try
                    {
                        var bfsBypassConfig = new BypassSliceConfig(Provider: _config.BypassProvider);
                        bfsBypass = await _bypassSlice.ExecuteAsync((bfsBypassConfig, bfsFetch), cancellationToken);
                    }
                    catch { /* ignore bypass failure */ }

                    var bfsHtml = bfsBypass?.Html ?? bfsFetch.Html;
                    var bfsContent = IsHtml(bfsHtml)
                        ? (await _htmlToMarkdown.ExecuteAsync(bfsHtml, cancellationToken)).Markdown
                        : bfsHtml;

                    var searchTermContext = intentResult?.CanonicalQuery ?? query;
                    if (!IsBfsPageRelevantToQuery(url, bfsContent, searchTermContext))
                        continue;

                    ExtractResult? bfsExtract = null;
                    if (!string.IsNullOrWhiteSpace(bfsContent) && bfsContent.Length >= 80)
                    {
                        try
                        {
                            using var extractCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                            extractCts.CancelAfter(TimeSpan.FromSeconds(12));
                            bfsExtract = await _extractSlice.ExecuteAsync(bfsContent, extractCts.Token);
                            if (bfsExtract?.Data is not null)
                            {
                                var root = bfsExtract.Data.RootElement;
                                if (string.IsNullOrWhiteSpace(asset.Title) &&
                                    root.TryGetProperty("title", out var t) &&
                                    t.GetString() is { } bfsTitle && !string.IsNullOrWhiteSpace(bfsTitle))
                                    asset = asset with { Title = bfsTitle };

                                if (root.TryGetProperty("summary", out var s) &&
                                    s.GetString() is { } bfsDesc && !string.IsNullOrWhiteSpace(bfsDesc) &&
                                    (string.IsNullOrWhiteSpace(asset.Description) || bfsDesc.Length > asset.Description.Length + 30))
                                    asset = asset with { Description = bfsDesc };

                                asset = asset with { RawMetadata = MergeRawMetadata(asset.RawMetadata, bfsExtract.Data) };
                            }
                        }
                        catch { /* ignore extract failure */ }
                    }

                    var (bfsMedia, bfsLinks) = ExtractMediaAndLinks(asset.Id, bfsHtml, bfsExtract, searchTermContext);
                    foreach (var m in bfsMedia)
                    {
                        if (mediaAcc.Count < 16 && seenMediaUrls.Add(m.Url))
                            mediaAcc.Add(m with { SortOrder = mediaAcc.Count });
                    }
                    foreach (var l in bfsLinks)
                    {
                        if (linkAcc.Count < 16 && seenLinkUrls.Add(l.Href))
                            linkAcc.Add(l);
                    }

                    // Collect links for the next depth level
                    if (depth < _crawlConfig.MaxDepth)
                        nextFrontier.AddRange(ExtractLinks(bfsHtml, _crawlConfig.FollowDomains, searchTermContext).Select(UrlNormalizer.Normalize));
                }

                currentFrontier = nextFrontier;
            }

            // Build SourceRecord entries for every fetched URL
            var sources = fetchedUrls
                .Select(u => new SourceRecord
                {
                    Provider = _config.FetchProvider,
                    SourceUrl = u,
                    FetchedAt = DateTimeOffset.UtcNow,
                    AssetId = asset.Id
                })
                .ToList();

            asset = asset with
            {
                Media = mediaAcc,
                Links = linkAcc,
                Sources = sources
            };

            if (shouldStore)
            {
                if (string.IsNullOrWhiteSpace(asset.Title))
                    asset = asset with { Title = intentResult?.CanonicalQuery ?? query };
                var storeResult = await _storeSlice.ExecuteAsync(asset, cancellationToken);
                context.Items["store"] = storeResult;
                asset = storeResult.Asset;
            }
        }

        if (string.IsNullOrWhiteSpace(asset.Title))
            asset = asset with { Title = intentResult?.CanonicalQuery ?? query };

        return asset;
    }

    private async Task<string> PrepareExtractInputAsync(string rawContent, string? searchQuery, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawContent))
            return string.Empty;

        if (IsHtml(rawContent))
            return (await _htmlToMarkdown.ExecuteAsync(rawContent, cancellationToken)).Markdown;

        if (TryFormatSearchResultsMarkdown(rawContent, searchQuery, out var searchMarkdown))
            return searchMarkdown;

        return rawContent;
    }

    private static bool TryFormatSearchResultsMarkdown(string rawJson, string? searchQuery, out string markdown)
    {
        markdown = string.Empty;
        var trimmed = rawJson.TrimStart();
        if (!trimmed.StartsWith('{'))
            return false;

        try
        {
            using var doc = JsonDocument.Parse(trimmed);
            if (!doc.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
                return false;

            var qText = !string.IsNullOrWhiteSpace(searchQuery)
                ? searchQuery
                : (doc.RootElement.TryGetProperty("query", out var qElem) ? qElem.GetString() : null);

            var sb = new System.Text.StringBuilder();
            if (!string.IsNullOrWhiteSpace(qText))
                sb.AppendLine($"# Search Results for: {qText}").AppendLine();

            var count = 0;
            foreach (var item in results.EnumerateArray())
            {
                if (count >= 12)
                    break;

                var title = GetStringProp(item, "title");
                var url = GetStringProp(item, "url");
                var snippet = GetStringProp(item, "content");
                var published = GetStringProp(item, "publishedDate");
                var image = GetStringProp(item, "img_src")
                    ?? GetStringProp(item, "thumbnail")
                    ?? GetStringProp(item, "thumbnail_src");

                if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(url) && string.IsNullOrWhiteSpace(snippet))
                    continue;
                if (!IsRelevantSearchItem(url, title, snippet, qText))
                    continue;

                count++;
                sb.AppendLine($"## {count}. {title ?? url}");
                if (!string.IsNullOrWhiteSpace(url))
                    sb.AppendLine($"URL: {url}");
                if (!string.IsNullOrWhiteSpace(published))
                    sb.AppendLine($"Published: {published}");
                if (!string.IsNullOrWhiteSpace(image))
                    sb.AppendLine($"Image: {image}");
                if (!string.IsNullOrWhiteSpace(snippet))
                    sb.AppendLine(snippet);
                sb.AppendLine();
            }

            if (count == 0)
                return false;

            markdown = sb.ToString();
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static (IReadOnlyList<AssetMedia> Media, IReadOnlyList<AssetLink> Links) ExtractMediaAndLinks(
        Guid assetId,
        string rawContent,
        ExtractResult? extractResult,
        string? searchQuery = null)
    {
        var media = new List<AssetMedia>();
        var links = new List<AssetLink>();
        var seenMedia = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenLinks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddMedia(string? url, string? altText = null)
        {
            if (media.Count >= 5 || !IsHttpUrl(url) || !seenMedia.Add(url!))
                return;
            if (Uri.TryCreate(url!.Trim(), UriKind.Absolute, out var mediaUri) &&
                !ShouldAllowMediaHostForQuery(mediaUri, searchQuery))
            {
                return;
            }

            media.Add(new AssetMedia
            {
                AssetId = assetId,
                MediaType = "image",
                Url = url!.Trim(),
                AltText = string.IsNullOrWhiteSpace(altText) ? null : altText.Trim(),
                SortOrder = media.Count
            });
        }

        void AddLink(string? href, string? label, string rel)
        {
            if (links.Count >= 10 || !IsHttpUrl(href) || !seenLinks.Add(href!))
                return;
            if (Uri.TryCreate(href!.Trim(), UriKind.Absolute, out var linkUri) && IsNoisyCrawlUrl(linkUri))
                return;

            links.Add(new AssetLink
            {
                AssetId = assetId,
                Rel = rel,
                Href = href!.Trim(),
                Label = string.IsNullOrWhiteSpace(label) ? null : label.Trim(),
                MediaType = "text/html"
            });
        }

        string? assetTitle = null;
        if (extractResult?.Data is not null)
        {
            var root = extractResult.Data.RootElement;
            assetTitle = GetStringProp(root, "title");
            AddMedia(GetStringProp(root, "imageUrl"), assetTitle);
        }

        var trimmed = rawContent.TrimStart();
        if (trimmed.StartsWith('{'))
        {
            try
            {
                using var doc = JsonDocument.Parse(trimmed);
                if (doc.RootElement.TryGetProperty("results", out var results) && results.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in results.EnumerateArray())
                    {
                        var itemUrl = GetStringProp(item, "url");
                        var itemTitle = GetStringProp(item, "title");
                        var itemSnippet = GetStringProp(item, "content");
                        if (!IsRelevantSearchItem(itemUrl, itemTitle, itemSnippet, searchQuery))
                            continue;
                        AddLink(itemUrl, itemTitle, links.Count == 0 ? "source" : "related");
                        AddMedia(GetStringProp(item, "img_src") ?? GetStringProp(item, "thumbnail") ?? GetStringProp(item, "thumbnail_src"), itemTitle ?? assetTitle);
                    }
                }
            }
            catch (JsonException) { }
        }
        else if (IsHtml(rawContent))
        {
            foreach (Match m in MetaTagRegex.Matches(rawContent))
            {
                var attrs = m.Value;
                if (attrs.Contains("og:image", StringComparison.OrdinalIgnoreCase) ||
                    attrs.Contains("twitter:image", StringComparison.OrdinalIgnoreCase))
                {
                    var contentMatch = ContentAttrRegex.Match(attrs);
                    if (contentMatch.Success)
                        AddMedia(contentMatch.Groups[1].Value, assetTitle);
                }
            }

            foreach (Match m in HrefRegex.Matches(rawContent))
            {
                AddLink(m.Groups[1].Value, null, links.Count == 0 ? "source" : "related");
                if (links.Count >= 10)
                    break;
            }
        }

        return (media, links);
    }

    private static readonly Regex MetaTagRegex = new(
        @"<meta\s+[^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ContentAttrRegex = new(
        @"content\s*=\s*[""'](https?://[^""'>\s]+)[""']",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static string? GetStringProp(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(name, out var prop) &&
        prop.ValueKind == JsonValueKind.String
            ? prop.GetString()
            : null;

    private static bool IsHttpUrl(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) &&
        !string.IsNullOrWhiteSpace(uri.Host) &&
        (uri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase) ||
         uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase));

    private static JsonDocument MergeRawMetadata(JsonDocument? existing, JsonDocument incoming)
    {
        if (existing is null)
            return JsonDocument.Parse(incoming.RootElement.GetRawText());

        var merged = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        if (existing.RootElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in existing.RootElement.EnumerateObject())
                merged[p.Name] = p.Value.Clone();
        }

        if (incoming.RootElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in incoming.RootElement.EnumerateObject())
            {
                if (p.Name.Equals("facts", StringComparison.OrdinalIgnoreCase) &&
                    p.Value.ValueKind == JsonValueKind.Object &&
                    merged.TryGetValue("facts", out var existingFacts) &&
                    existingFacts.ValueKind == JsonValueKind.Object)
                {
                    var factDict = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
                    foreach (var ef in existingFacts.EnumerateObject())
                        factDict[ef.Name] = ef.Value.Clone();
                    foreach (var nf in p.Value.EnumerateObject())
                    {
                        if (!factDict.ContainsKey(nf.Name) && nf.Value.ValueKind != JsonValueKind.Null)
                            factDict[nf.Name] = nf.Value.Clone();
                    }
                    merged["facts"] = JsonSerializer.SerializeToElement(factDict);
                }
                else if (p.Name.Equals("tags", StringComparison.OrdinalIgnoreCase) &&
                         p.Value.ValueKind == JsonValueKind.Array &&
                         merged.TryGetValue("tags", out var existingTags) &&
                         existingTags.ValueKind == JsonValueKind.Array)
                {
                    var tags = existingTags.EnumerateArray()
                        .Concat(p.Value.EnumerateArray())
                        .Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : null)
                        .Where(s => !string.IsNullOrWhiteSpace(s))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    merged["tags"] = JsonSerializer.SerializeToElement(tags);
                }
                else if (!merged.ContainsKey(p.Name) || merged[p.Name].ValueKind == JsonValueKind.Null)
                {
                    merged[p.Name] = p.Value.Clone();
                }
            }
        }

        return JsonDocument.Parse(JsonSerializer.Serialize(merged));
    }

    private static bool TryGetFirstSearchSnippet(string rawContent, out string snippet)
    {
        snippet = string.Empty;
        var trimmed = rawContent.TrimStart();
        if (!trimmed.StartsWith('{'))
            return false;

        try
        {
            using var doc = JsonDocument.Parse(trimmed);
            if (!doc.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
                return false;

            foreach (var item in results.EnumerateArray())
            {
                var content = GetStringProp(item, "content");
                if (!string.IsNullOrWhiteSpace(content))
                {
                    snippet = content.Trim();
                    return true;
                }
            }
        }
        catch (JsonException) { }

        return false;
    }

    /// <summary>
    /// Returns true if the input looks like raw HTML (starts with '&lt;' or contains '&lt;html').
    /// </summary>
    private static bool IsHtml(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return false;
        var trimmed = input.TrimStart();
        return trimmed.StartsWith('<') || trimmed.Contains("<html", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Extracts absolute http(s) links from HTML anchors or SearXNG/DeepSearch JSON results,
    /// filtered by FollowDomains if non-empty.
    /// </summary>
    private static List<string> ExtractLinks(string htmlOrJson, string[] followDomains, string? searchQuery = null)
    {
        var links = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAdd(string? rawUrl)
        {
            if (!IsHttpUrl(rawUrl))
                return;
            var uri = new Uri(rawUrl!.Trim(), UriKind.Absolute);
            if (IsNoisyCrawlUrl(uri))
                return;
            if (followDomains.Length > 0)
            {
                var host = uri.Host;
                if (!followDomains.Any(d => host.Equals(d, StringComparison.OrdinalIgnoreCase)
                                         || host.EndsWith("." + d, StringComparison.OrdinalIgnoreCase)))
                    return;
            }
            if (seen.Add(uri.AbsoluteUri))
                links.Add(uri.AbsoluteUri);
        }

        var trimmed = htmlOrJson?.TrimStart() ?? string.Empty;
        if (trimmed.StartsWith('{'))
        {
            try
            {
                using var doc = JsonDocument.Parse(trimmed);
                if (doc.RootElement.TryGetProperty("results", out var results) && results.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in results.EnumerateArray())
                    {
                        var itemUrl = GetStringProp(item, "url");
                        var itemTitle = GetStringProp(item, "title");
                        var itemSnippet = GetStringProp(item, "content");
                        if (IsRelevantSearchItem(itemUrl, itemTitle, itemSnippet, searchQuery))
                            TryAdd(itemUrl);
                    }
                }
            }
            catch (JsonException) { }
        }

        foreach (Match match in HrefRegex.Matches(htmlOrJson ?? string.Empty))
            TryAdd(match.Groups[1].Value);

        return links;
    }

    private static bool IsNoisyCrawlUrl(Uri uri)
    {
        var host = uri.Host.ToLowerInvariant();
        var path = uri.AbsolutePath.ToLowerInvariant();
        if (host is "www.mi.com" or "mi.com" or "de.wikipedia.org" or "de.m.wikipedia.org" or "www.wikipedia.de" or "wikipedia.de" or "ticker.wikipedia.de" or "www.wikimedia.de" or "wikimedia.de"
            or "instagram.com" or "www.instagram.com" or "facebook.com" or "www.facebook.com" or "twitter.com" or "x.com" or "tiktok.com" or "www.tiktok.com"
            or "vkvideo.ru" or "youtube.com" or "www.youtube.com" or "youtu.be" or "accounts.google.com"
            or "polleverywhere.com" or "www.polleverywhere.com" or "lookmovie0.to" or "isaidub.green" or "hdmovie2a.asia"
            || host.EndsWith(".mi.com", StringComparison.Ordinal)
            || host.EndsWith(".instagram.com", StringComparison.Ordinal))
        {
            return true;
        }
        return path is "/" or "/mainindex.html" or "/policies/" or "/accounts/login/"
            || (path.StartsWith("/de/", StringComparison.Ordinal) && host.Contains("mi.com", StringComparison.Ordinal));
    }

    private static readonly Regex JavCodeRegex = new(@"\b[a-z]{2,6}-\d{2,5}\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex YearTokenRegex = new(@"^(?:19|20)\d{2}$", RegexOptions.Compiled);

    private static bool ShouldAllowMediaHostForQuery(Uri uri, string? query)
    {
        var host = uri.Host.ToLowerInvariant();
        if (host is "pics.dmm.co.jp" or "javstore.net" or "img2.javstore.net" or "javarchive.com")
        {
            return !string.IsNullOrWhiteSpace(query) &&
                   (query.Contains("jav", StringComparison.OrdinalIgnoreCase) || JavCodeRegex.IsMatch(query));
        }
        return true;
    }

    private static readonly HashSet<string> Stopwords = new(StringComparer.OrdinalIgnoreCase)
    {
        "film", "series", "movie", "trailer", "preview", "official", "with", "from", "that", "this",
        "into", "your", "have", "about", "what", "when", "then", "work", "will", "were", "been",
        "more", "some", "very", "just", "like", "make", "time", "only", "most", "scene", "video",
        "free", "full", "review", "synopsis", "cast", "rating"
    };

    private static List<string> ExtractDistinctiveQueryTokens(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return [];

        return query
            .Split([' ', '-', '_', '/', '.', ',', ':', ';', '"', '\'', '(', ')', '!', '?'], StringSplitOptions.RemoveEmptyEntries)
            .Select(w => new string(w.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant())
            .Where(w => w.Length >= 4 && !Stopwords.Contains(w) && !YearTokenRegex.IsMatch(w))
            .Distinct()
            .ToList();
    }

    private static bool IsGenericWikipediaCollision(Uri uri, string combinedLowerText, string? query)
    {
        if (!uri.Host.EndsWith("wikipedia.org", StringComparison.OrdinalIgnoreCase))
            return false;
        if (string.IsNullOrWhiteSpace(query))
            return false;

        var q = query.ToLowerInvariant();
        var wantsMedia = q.Contains("tv series", StringComparison.Ordinal) || q.Contains("series", StringComparison.Ordinal)
                         || q.Contains("film", StringComparison.Ordinal) || q.Contains("movie", StringComparison.Ordinal);
        if (!wantsMedia)
            return false;

        // Disambiguated media articles usually include _( or film/series keywords
        if (uri.AbsolutePath.Contains("_series)", StringComparison.OrdinalIgnoreCase) ||
            uri.AbsolutePath.Contains("_film)", StringComparison.OrdinalIgnoreCase) ||
            uri.AbsolutePath.Contains("_TV_", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return !combinedLowerText.Contains("television", StringComparison.Ordinal) &&
               !combinedLowerText.Contains("tv series", StringComparison.Ordinal) &&
               !combinedLowerText.Contains("miniseries", StringComparison.Ordinal) &&
               !combinedLowerText.Contains("directed by", StringComparison.Ordinal) &&
               !combinedLowerText.Contains("science fiction", StringComparison.Ordinal) &&
               !combinedLowerText.Contains("starring", StringComparison.Ordinal);
    }

    private static bool IsRelevantSearchItem(string? url, string? title, string? snippet, string? query)
    {
        if (!IsHttpUrl(url))
            return false;

        var uri = new Uri(url!.Trim(), UriKind.Absolute);
        if (IsNoisyCrawlUrl(uri) || !ShouldAllowMediaHostForQuery(uri, query))
            return false;

        var host = uri.Host.ToLowerInvariant();
        if (host is "javstore.net" or "www.javstore.net" or "javarchive.com" or "www.javarchive.com")
        {
            if (string.IsNullOrWhiteSpace(query) || (!query.Contains("jav", StringComparison.OrdinalIgnoreCase) && !JavCodeRegex.IsMatch(query)))
                return false;
        }

        var combined = $"{uri.AbsoluteUri} {title} {snippet}".ToLowerInvariant();
        if (IsGenericWikipediaCollision(uri, combined, query))
            return false;

        var tokens = ExtractDistinctiveQueryTokens(query);
        if (tokens.Count == 0)
            return true;

        var matchCount = tokens.Count(t => combined.Contains(t, StringComparison.Ordinal));
        var needed = tokens.Count >= 4 ? 2 : 1;
        if (matchCount >= needed)
            return true;

        // Permit single strong distinctive title/studio token >= 7 chars (e.g. 'jodidamente', 'inception')
        return tokens.Any(t => t.Length >= 7 && combined.Contains(t, StringComparison.Ordinal));
    }

    private static bool IsBfsPageRelevantToQuery(string url, string content, string query)
    {
        if (string.IsNullOrWhiteSpace(content))
            return false;

        var header = content.Length > 1500 ? content[..1500].ToLowerInvariant() : content.ToLowerInvariant();
        var lowerUrl = url.ToLowerInvariant();

        if (header.Contains("enable javascript", StringComparison.Ordinal) && content.Length < 400)
            return false;

        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            if (IsNoisyCrawlUrl(uri) || IsGenericWikipediaCollision(uri, header, query))
                return false;
        }

        var tokens = ExtractDistinctiveQueryTokens(query);
        if (tokens.Count == 0)
            return true;

        var matchCount = tokens.Count(t => lowerUrl.Contains(t, StringComparison.Ordinal) || header.Contains(t, StringComparison.Ordinal));
        var needed = tokens.Count >= 3 ? 2 : 1;
        return matchCount >= needed || tokens.Any(t => t.Length >= 7 && (lowerUrl.Contains(t, StringComparison.Ordinal) || header.Contains(t, StringComparison.Ordinal)));
    }

    private static string BuildSearchUrl(string query)
        => $"https://www.google.com/search?q={Uri.EscapeDataString(query)}";
}
