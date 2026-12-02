using IntelligenceEngine.Core.Registry;
using IntelligenceEngine.Slices.Fetch;

namespace IntelligenceEngine.Slices.Bypass;

/// <summary>
/// Pass-through bypass slice that returns the <see cref="FetchResult"/> unchanged.
/// </summary>
[SlicePlugin("none", DisplayName = "No Bypass")]
public sealed class NoneBypassSlice : IBypassSlice
{
    public Task<BypassResult> ExecuteAsync(
        (BypassSliceConfig Config, FetchResult FetchResult) input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input.FetchResult);
        return Task.FromResult(BypassResult.FromFetchResult(input.FetchResult));
    }
}
