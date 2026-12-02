using IntelligenceEngine.Core.Registry;

namespace IntelligenceEngine.Slices.Intent;

/// <summary>
/// Keyword-based intent classifier.
/// Looks for well-known terms in the query to detect the asset type,
/// then strips those terms to produce a canonical search query.
/// </summary>
[SlicePlugin("keyword", DisplayName = "Keyword Intent Classifier")]
public sealed class KeywordIntentSlice : IIntentSlice
{
    // Map from lowercase trigger keywords to asset-type strings.
    private static readonly IReadOnlyDictionary<string, string> KeywordMap =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // Movie
            { "film",     "movie" },
            { "filmi",    "movie" },   // common Turkish/Finnish suffix
            { "movie",    "movie" },
            { "movies",   "movie" },
            { "cinema",   "movie" },
            { "sinema",   "movie" },   // Turkish
            // Book
            { "book",     "book"  },
            { "books",    "book"  },
            { "novel",    "book"  },
            { "kitap",    "book"  },   // Turkish
            // Music
            { "music",    "music" },
            { "song",     "music" },
            { "album",    "music" },
            { "müzik",    "music" },   // Turkish
            // TV / Series
            { "series",   "series" },
            { "tv",       "series" },
            { "show",     "series" },
            { "dizi",     "series" },  // Turkish
        };

    /// <inheritdoc />
    public Task<IntentResult> ExecuteAsync(
        string input,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input))
            return Task.FromResult(new IntentResult("unknown", input ?? string.Empty));

        var tokens = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string detectedType = "unknown";
        var remainingTokens = new List<string>(tokens.Length);

        foreach (var token in tokens)
        {
            if (KeywordMap.TryGetValue(token, out var assetType))
            {
                // First keyword wins for type detection; always strip keyword tokens.
                if (detectedType == "unknown")
                    detectedType = assetType;
                // Don't add keyword token to canonical query
            }
            else
            {
                remainingTokens.Add(token);
            }
        }

        var canonical = remainingTokens.Count > 0
            ? string.Join(" ", remainingTokens)
            : input.Trim();

        return Task.FromResult(new IntentResult(detectedType, canonical));
    }
}
