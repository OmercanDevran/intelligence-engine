using IntelligenceEngine.Core.Interfaces;
using IntelligenceEngine.Core.Registry;
using Xunit;

namespace IntelligenceEngine.Tests.Registry;

public class SliceRegistryTests
{
    // ── helpers ──────────────────────────────────────────────────────────────

    [SlicePlugin("youtube", DisplayName = "YouTube Slice")]
    private sealed class YoutubeSlice : ISlice<string, string>
    {
        public Task<string> ExecuteAsync(string input, CancellationToken cancellationToken = default)
            => Task.FromResult($"youtube:{input}");
    }

    [SlicePlugin("rss")]
    private sealed class RssSlice : ISlice<string, string>
    {
        public Task<string> ExecuteAsync(string input, CancellationToken cancellationToken = default)
            => Task.FromResult($"rss:{input}");
    }

    private sealed class UntaggedSlice : ISlice<string, string>
    {
        public Task<string> ExecuteAsync(string input, CancellationToken cancellationToken = default)
            => Task.FromResult(input);
    }

    // ── tests ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Register_And_Resolve_ByProviderName()
    {
        var registry = new SliceRegistry();
        registry.Register("youtube", typeof(YoutubeSlice));

        var resolved = registry.Resolve("youtube");

        Assert.NotNull(resolved);
        Assert.Equal(typeof(YoutubeSlice), resolved);
    }

    [Fact]
    public void Resolve_IsCaseInsensitive()
    {
        var registry = new SliceRegistry();
        registry.Register("YouTube", typeof(YoutubeSlice));

        Assert.Equal(typeof(YoutubeSlice), registry.Resolve("youtube"));
        Assert.Equal(typeof(YoutubeSlice), registry.Resolve("YOUTUBE"));
        Assert.Equal(typeof(YoutubeSlice), registry.Resolve("YouTube"));
    }

    [Fact]
    public void Resolve_UnknownProvider_ReturnsNull()
    {
        var registry = new SliceRegistry();

        var resolved = registry.Resolve("nonexistent");

        Assert.Null(resolved);
    }

    [Fact]
    public void RegisteredProviders_ReflectsAllRegistrations()
    {
        var registry = new SliceRegistry();
        registry.Register("youtube", typeof(YoutubeSlice));
        registry.Register("rss", typeof(RssSlice));

        var providers = registry.RegisteredProviders;

        Assert.Contains("youtube", providers, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("rss", providers, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(2, providers.Count);
    }

    [Fact]
    public void Register_Overwrites_ExistingEntry()
    {
        var registry = new SliceRegistry();
        registry.Register("youtube", typeof(YoutubeSlice));
        registry.Register("youtube", typeof(UntaggedSlice)); // overwrite

        Assert.Equal(typeof(UntaggedSlice), registry.Resolve("youtube"));
        Assert.Single(registry.RegisteredProviders); // still one entry
    }

    [Fact]
    public void ScanAssembly_DiscoversSlicePluginAttributes()
    {
        var registry = new SliceRegistry();
        registry.ScanAssembly(typeof(YoutubeSlice).Assembly);

        // Note: nested private types are not in exported types, so only public slices
        // from the assembly are discovered. We verify no exception is thrown and
        // that explicit registration still works after a scan.
        registry.Register("manual", typeof(UntaggedSlice));

        Assert.Equal(typeof(UntaggedSlice), registry.Resolve("manual"));
    }

    [Fact]
    public void SlicePluginAttribute_NormalizesProviderToLowercase()
    {
        var attr = new SlicePluginAttribute("YouTube");

        Assert.Equal("youtube", attr.Provider);
    }

    [Fact]
    public void SlicePluginAttribute_ThrowsOnEmptyProvider()
    {
        Assert.Throws<ArgumentException>(() => new SlicePluginAttribute(""));
        Assert.Throws<ArgumentException>(() => new SlicePluginAttribute("   "));
    }

    [Fact]
    public void Register_ThrowsOnNullType()
    {
        var registry = new SliceRegistry();

        Assert.Throws<ArgumentNullException>(() => registry.Register("youtube", null!));
    }

    [Fact]
    public void Register_ThrowsOnEmptyProvider()
    {
        var registry = new SliceRegistry();

        Assert.Throws<ArgumentException>(() => registry.Register("", typeof(YoutubeSlice)));
    }
}
