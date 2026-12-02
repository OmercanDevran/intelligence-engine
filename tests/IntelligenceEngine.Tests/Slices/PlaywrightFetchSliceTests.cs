using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Registry;
using IntelligenceEngine.Slices.Fetch;
using Xunit;

namespace IntelligenceEngine.Tests.Slices;

public class PlaywrightFetchSliceTests
{
    // ── SlicePlugin attribute discovery ──────────────────────────────────────

    [Fact]
    public void SlicePlugin_Attribute_IsRegistered()
    {
        var registry = new SliceRegistry();
        registry.ScanAssembly(typeof(PlaywrightFetchSlice).Assembly);

        var type = registry.Resolve("playwright");

        Assert.Equal(typeof(PlaywrightFetchSlice), type);
    }

    // ── PlaywrightConfig defaults ─────────────────────────────────────────────

    [Fact]
    public void PlaywrightConfig_Defaults()
    {
        var config = new PlaywrightConfig();

        Assert.Equal(30000, config.TimeoutMs);
        Assert.True(config.Headless);
    }
}
