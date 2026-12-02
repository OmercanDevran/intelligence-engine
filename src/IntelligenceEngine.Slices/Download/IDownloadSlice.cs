using IntelligenceEngine.Core.Interfaces;

namespace IntelligenceEngine.Slices.Download;

/// <summary>
/// A slice that downloads a URL and returns a <see cref="DownloadResult"/>
/// describing the local file that was written.
/// </summary>
public interface IDownloadSlice : ISlice<string, DownloadResult>
{
}
