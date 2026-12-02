using IntelligenceEngine.Core.Interfaces;

namespace IntelligenceEngine.Slices.Intent;

/// <summary>
/// A slice that classifies a natural-language query into an asset type
/// and returns a canonical query string.
/// </summary>
public interface IIntentSlice : ISlice<string, IntentResult>
{
}
