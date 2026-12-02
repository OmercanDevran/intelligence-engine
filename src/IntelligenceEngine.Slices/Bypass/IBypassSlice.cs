using IntelligenceEngine.Core.Interfaces;
using IntelligenceEngine.Slices.Fetch;

namespace IntelligenceEngine.Slices.Bypass;

/// <summary>
/// A slice that applies a bypass strategy (e.g., anti-bot circumvention) to a fetch result.
/// </summary>
public interface IBypassSlice : ISlice<(BypassSliceConfig Config, FetchResult FetchResult), BypassResult>
{
}
