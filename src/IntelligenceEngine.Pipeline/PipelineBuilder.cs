using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Registry;
using IntelligenceEngine.Slices.Bypass;
using IntelligenceEngine.Slices.Enrich;
using IntelligenceEngine.Slices.Extract;
using IntelligenceEngine.Slices.Fetch;
using IntelligenceEngine.Slices.Intent;
using IntelligenceEngine.Slices.Store;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace IntelligenceEngine.Pipeline;

/// <summary>
/// Builds a runnable <see cref="IPipeline"/> by resolving each pipeline stage's slice
/// implementation from <see cref="ISliceRegistry"/> using the provider name in <see cref="EngineConfig"/>.
///
/// When the shared registry has multiple types registered under the same provider name
/// (e.g. "http-direct" is used by both a fetch slice and a download slice), the builder
/// narrows resolution to the type that also implements the required stage interface.
/// </summary>
public sealed class PipelineBuilder : IPipelineBuilder
{
    private readonly ISliceRegistry _registry;
    private readonly IServiceProvider _serviceProvider;

    // Assemblies to scan when the shared registry resolves to the wrong interface type
    private static readonly Assembly SlicesAssembly =
        typeof(KeywordIntentSlice).Assembly;

    public PipelineBuilder(ISliceRegistry registry, IServiceProvider serviceProvider)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
    }

    /// <inheritdoc />
    public IPipeline Build(EngineConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        // When FetchProvider is "deep-search" or "deep-think", use a standard fetch slice (searxng) for the
        // normal pipeline path; DeepSearchSlice/DeepThinkSlice are wired separately and invoked from the fetch stage.
        var fetchProvider = string.Equals(config.FetchProvider, "deep-search", StringComparison.OrdinalIgnoreCase)
            || string.Equals(config.FetchProvider, "deep-think", StringComparison.OrdinalIgnoreCase)
            ? "searxng"
            : config.FetchProvider;

        var intentSlice = ResolveSlice<IIntentSlice>(config.IntentProvider);
        var fetchSlice = ResolveSlice<IFetchSlice>(fetchProvider);
        var bypassSlice = ResolveSlice<IBypassSlice>(config.BypassProvider);
        var extractSlice = ResolveSlice<IExtractSlice>(config.ExtractProvider);
        var enrichSlice = ResolveSlice<IEnrichSlice>(config.EnrichProvider);
        var storeSlice = ResolveSlice<IStoreSlice>(config.StoreProvider);

        var crawlConfig = config.Crawl ?? new IntelligenceEngine.Core.Config.CrawlConfig();
        var fetchConfig = config.Fetch ?? new IntelligenceEngine.Core.Config.FetchConfig();

        // Resolve a direct page fetcher for BFS link crawling when the primary provider is a search engine.
        IFetchSlice? pageFetchSlice = null;
        if (string.Equals(fetchProvider, "searxng", StringComparison.OrdinalIgnoreCase) && crawlConfig.MaxDepth >= 1)
        {
            try
            {
                pageFetchSlice = ResolveSlice<IFetchSlice>("http-direct");
            }
            catch
            {
                pageFetchSlice = null;
            }
        }

        // Resolve IDeepSearchSlice when deep-search mode is active
        IDeepSearchSlice? deepSearchSlice = null;
        var isDeepSearch = string.Equals(config.FetchProvider, "deep-search", StringComparison.OrdinalIgnoreCase)
            || string.Equals(config.SearchMode.Mode, "deep-search", StringComparison.OrdinalIgnoreCase);
        if (isDeepSearch)
        {
            deepSearchSlice = ActivatorUtilities.CreateInstance<DeepSearchSlice>(_serviceProvider);
        }

        // Resolve IDeepThinkSlice when deep-think mode is active
        IDeepThinkSlice? deepThinkSlice = null;
        var isDeepThink = string.Equals(config.FetchProvider, "deep-think", StringComparison.OrdinalIgnoreCase)
            || string.Equals(config.SearchMode.Mode, "deep-think", StringComparison.OrdinalIgnoreCase);
        if (isDeepThink)
        {
            deepThinkSlice = ActivatorUtilities.CreateInstance<DeepThinkSlice>(_serviceProvider);
        }

        return new Pipeline(config, crawlConfig, fetchConfig, intentSlice, fetchSlice, bypassSlice, extractSlice, enrichSlice, storeSlice, deepSearchSlice, deepThinkSlice, pageFetchSlice);
    }

    /// <summary>
    /// Resolves the concrete type for <paramref name="provider"/> that also implements
    /// <typeparamref name="TSlice"/>, then activates it via DI.
    /// </summary>
    private TSlice ResolveSlice<TSlice>(string provider) where TSlice : notnull
    {
        // First try the shared registry — if the returned type already implements TSlice, use it.
        var registryType = _registry.Resolve(provider);
        if (registryType is not null && typeof(TSlice).IsAssignableFrom(registryType))
            return Activate<TSlice>(registryType, provider);

        // The registry resolved to a type for a different slice category with the same provider name
        // (e.g. "http-direct" maps to HttpDirectDownloadSlice, but we need IFetchSlice).
        // Fall back to scanning the slices assembly for the right combination.
        var sliceType = FindSliceType<TSlice>(provider);
        if (sliceType is not null)
            return Activate<TSlice>(sliceType, provider);

        throw new InvalidOperationException(
            $"No slice implementing '{typeof(TSlice).Name}' found for provider '{provider}'. " +
            $"Make sure the slice assembly has been scanned and the provider name is correct.");
    }

    /// <summary>
    /// Scans the slices assembly for a type that is decorated with <see cref="SlicePluginAttribute"/>
    /// for the given <paramref name="provider"/> AND implements <typeparamref name="TSlice"/>.
    /// </summary>
    private static Type? FindSliceType<TSlice>(string provider)
    {
        var sliceInterface = typeof(TSlice);
        return SlicesAssembly.GetExportedTypes().FirstOrDefault(t =>
        {
            var attr = t.GetCustomAttribute<SlicePluginAttribute>();
            return attr is not null &&
                   string.Equals(attr.Provider, provider, StringComparison.OrdinalIgnoreCase) &&
                   sliceInterface.IsAssignableFrom(t);
        });
    }

    private TSlice Activate<TSlice>(Type sliceType, string provider) where TSlice : notnull
    {
        var instance = ActivatorUtilities.CreateInstance(_serviceProvider, sliceType);
        if (instance is not TSlice typedSlice)
            throw new InvalidOperationException(
                $"Slice type '{sliceType.FullName}' registered for provider '{provider}' " +
                $"does not implement '{typeof(TSlice).Name}'.");
        return typedSlice;
    }
}
