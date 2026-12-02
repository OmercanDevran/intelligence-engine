using IntelligenceEngine.Core.Registry;
using Microsoft.Extensions.DependencyInjection;

namespace IntelligenceEngine.Pipeline;

/// <summary>
/// Extension methods for registering the intelligence pipeline services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers all services required by the intelligence pipeline:
    /// <list type="bullet">
    ///   <item><see cref="SliceRegistry"/> (singleton) as <see cref="ISliceRegistry"/>, pre-scanned with the Slices assembly</item>
    ///   <item><see cref="PipelineBuilder"/> (singleton) as <see cref="IPipelineBuilder"/></item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// Call this method in your DI configuration (e.g., <c>builder.Services.AddIntelligencePipeline()</c>).
    /// You still need to register concrete slice dependencies (e.g., <see cref="IHttpClientFactory"/>,
    /// <see cref="IntelligenceEngine.Slices.Store.AssetDbContext"/>) separately.
    /// </remarks>
    public static IServiceCollection AddIntelligencePipeline(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Register a singleton SliceRegistry and auto-scan the Slices assembly
        services.AddSingleton<ISliceRegistry>(sp =>
        {
            var registry = new SliceRegistry();
            registry.ScanAssembly(typeof(IntelligenceEngine.Slices.Intent.KeywordIntentSlice).Assembly);
            return registry;
        });

        // Register the pipeline builder
        services.AddSingleton<IPipelineBuilder, PipelineBuilder>();

        return services;
    }
}
