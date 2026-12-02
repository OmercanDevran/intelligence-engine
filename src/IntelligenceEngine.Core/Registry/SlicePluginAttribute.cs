namespace IntelligenceEngine.Core.Registry;

/// <summary>
/// Marks a class as a slice plugin for a specific provider.
/// The <see cref="SliceRegistry"/> discovers slices via this attribute.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class SlicePluginAttribute : Attribute
{
    /// <summary>
    /// The provider name this slice handles (e.g. "youtube", "rss", "twitter").
    /// </summary>
    public string Provider { get; }

    /// <summary>
    /// Optional display name for tooling / documentation.
    /// </summary>
    public string? DisplayName { get; init; }

    public SlicePluginAttribute(string provider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        Provider = provider.ToLowerInvariant();
    }
}
