namespace IntelligenceEngine.Slices.Intent;

/// <summary>
/// The result of intent classification: the detected asset type and a
/// canonical (cleaned-up) version of the original query.
/// </summary>
/// <param name="AssetType">
/// Detected type of asset, e.g. "movie", "book", "music", "unknown".
/// </param>
/// <param name="CanonicalQuery">
/// The query with intent keywords stripped, ready for downstream search.
/// </param>
public record IntentResult(string AssetType, string CanonicalQuery);
