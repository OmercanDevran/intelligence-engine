using IntelligenceEngine.Core.Config;

namespace IntelligenceEngine.Pipeline;

/// <summary>
/// Builds a runnable <see cref="IPipeline"/> from an <see cref="EngineConfig"/>.
/// </summary>
public interface IPipelineBuilder
{
    /// <summary>
    /// Reads <paramref name="config"/> to determine slice order and resolves each slice
    /// from the slice registry by provider name, then returns a configured pipeline.
    /// </summary>
    /// <param name="config">The engine configuration driving provider selection and stage order.</param>
    /// <returns>A fully-configured <see cref="IPipeline"/> ready to execute queries.</returns>
    IPipeline Build(EngineConfig config);
}
