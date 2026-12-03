namespace IntelligenceEngine.Slices.Fetch;

/// <summary>
/// Utility class for normalizing URLs: strips UTM query parameters,
/// removes trailing slashes from the path, and strips URL fragments.
/// </summary>
public static class UrlNormalizer
{
    private static readonly HashSet<string> UtmParams = new(StringComparer.OrdinalIgnoreCase)
    {
        "utm_source",
        "utm_medium",
        "utm_campaign",
        "utm_content",
        "utm_term"
    };

    /// <summary>
    /// Normalizes a URL by:
    /// <list type="bullet">
    ///   <item>Stripping UTM query parameters (utm_source, utm_medium, utm_campaign, utm_content, utm_term)</item>
    ///   <item>Removing trailing slashes from the path (but not from the host/root)</item>
    ///   <item>Stripping URL fragments (#…)</item>
    /// </list>
    /// Returns the original string unchanged if it cannot be parsed as an absolute URL.
    /// </summary>
    public static string Normalize(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return url;

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return url;

        // Only process http/https URLs; return others unchanged
        if (!uri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase) &&
            !uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
            return url;

        // Build a new query string without UTM parameters
        var query = uri.Query;
        var filteredQuery = string.Empty;

        if (!string.IsNullOrEmpty(query))
        {
            // Parse and filter query params
            var queryString = query.TrimStart('?');
            var parts = queryString.Split('&', StringSplitOptions.RemoveEmptyEntries);
            var kept = parts
                .Where(p =>
                {
                    var key = p.Split('=')[0];
                    return !UtmParams.Contains(key);
                })
                .ToArray();

            filteredQuery = kept.Length > 0 ? "?" + string.Join("&", kept) : string.Empty;
        }

        // Remove trailing slashes from path (keep root "/" as-is)
        var path = uri.AbsolutePath;
        if (path.Length > 1 && path.EndsWith('/'))
            path = path.TrimEnd('/');

        // Reconstruct without fragment
        var sb = new System.Text.StringBuilder();
        sb.Append(uri.Scheme);
        sb.Append("://");
        sb.Append(uri.Authority);
        sb.Append(path);
        sb.Append(filteredQuery);
        // Fragment intentionally omitted

        return sb.ToString();
    }
}
