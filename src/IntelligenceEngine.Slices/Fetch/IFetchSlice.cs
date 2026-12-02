using IntelligenceEngine.Core.Interfaces;

namespace IntelligenceEngine.Slices.Fetch;

/// <summary>
/// A slice that fetches raw HTML content from a URL.
/// </summary>
public interface IFetchSlice : ISlice<FetchSliceConfig, FetchResult>
{
}
