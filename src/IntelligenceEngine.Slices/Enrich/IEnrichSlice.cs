using System.Text.Json;
using IntelligenceEngine.Core.Interfaces;
using IntelligenceEngine.Core.Models;

namespace IntelligenceEngine.Slices.Enrich;

/// <summary>
/// An enrich slice takes an <see cref="Asset"/> and returns an <see cref="EnrichResult"/>
/// containing enrichment data from an external provider.
/// </summary>
public interface IEnrichSlice : ISlice<Asset, EnrichResult>
{
    /// <summary>The provider name this slice handles (e.g. "tmdb-stub").</summary>
    string Provider { get; }
}
