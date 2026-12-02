using IntelligenceEngine.Core.Registry;
using IntelligenceEngine.Slices.Intent;
using Xunit;

namespace IntelligenceEngine.Tests.Slices;

public class IntentSliceTests
{
    // ── KeywordIntentSlice ────────────────────────────────────────────────────

    [Fact]
    public async Task KeywordIntentSlice_MatrixFilmi_DetectsMovie()
    {
        var slice = new KeywordIntentSlice();
        var result = await slice.ExecuteAsync("Matrix filmi");

        Assert.Equal("movie", result.AssetType);
        Assert.Equal("Matrix", result.CanonicalQuery);
    }

    [Theory]
    [InlineData("The Matrix movie",      "movie",   "The Matrix")]
    [InlineData("Inception film",        "movie",   "Inception")]
    [InlineData("Harry Potter book",     "book",    "Harry Potter")]
    [InlineData("Harry Potter novel",    "book",    "Harry Potter")]
    [InlineData("Beatles album",         "music",   "Beatles")]
    [InlineData("Breaking Bad series",   "series",  "Breaking Bad")]
    [InlineData("Breaking Bad tv",       "series",  "Breaking Bad")]
    [InlineData("unknown query",         "unknown", "unknown query")]
    public async Task KeywordIntentSlice_ClassifiesQueryCorrectly(
        string input, string expectedType, string expectedCanonical)
    {
        var slice = new KeywordIntentSlice();
        var result = await slice.ExecuteAsync(input);

        Assert.Equal(expectedType, result.AssetType);
        Assert.Equal(expectedCanonical, result.CanonicalQuery);
    }

    [Fact]
    public async Task KeywordIntentSlice_EmptyInput_ReturnsUnknown()
    {
        var slice = new KeywordIntentSlice();
        var result = await slice.ExecuteAsync(string.Empty);

        Assert.Equal("unknown", result.AssetType);
    }

    [Fact]
    public async Task KeywordIntentSlice_MultipleKeywords_FirstKeywordWins()
    {
        var slice = new KeywordIntentSlice();
        // "movie" comes before "book" — movie should win
        var result = await slice.ExecuteAsync("some movie book title");

        Assert.Equal("movie", result.AssetType);
        Assert.Equal("some title", result.CanonicalQuery);
    }

    // ── OpenAiStubIntentSlice ─────────────────────────────────────────────────

    [Fact]
    public async Task OpenAiStubIntentSlice_DefaultCtor_ReturnsFixedResult()
    {
        var slice = new OpenAiStubIntentSlice();
        var result = await slice.ExecuteAsync("any query");

        Assert.Equal("movie", result.AssetType);
        Assert.Equal("stub query", result.CanonicalQuery);
    }

    [Fact]
    public async Task OpenAiStubIntentSlice_CustomFixedResult_AlwaysReturnsSame()
    {
        var fixed_ = new IntentResult("book", "canonical book query");
        var slice = new OpenAiStubIntentSlice(fixed_);

        var result1 = await slice.ExecuteAsync("first call");
        var result2 = await slice.ExecuteAsync("second call");

        Assert.Equal("book", result1.AssetType);
        Assert.Equal("canonical book query", result1.CanonicalQuery);
        Assert.Equal(result1, result2);
    }

    [Fact]
    public async Task OpenAiStubIntentSlice_MakesNoNetworkCalls()
    {
        // Verify the stub returns immediately without any I/O by using a very
        // short cancellation token that is already cancelled.
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var slice = new OpenAiStubIntentSlice();
        // Should NOT throw OperationCanceledException since it doesn't do real async work.
        var result = await slice.ExecuteAsync("any query", cts.Token);

        Assert.NotNull(result);
    }

    // ── SliceRegistry discovery ───────────────────────────────────────────────

    [Fact]
    public void SliceRegistry_ScanAssembly_DiscoversKeywordProvider()
    {
        var registry = new SliceRegistry();
        registry.ScanAssembly(typeof(KeywordIntentSlice).Assembly);

        var type = registry.Resolve("keyword");

        Assert.NotNull(type);
        Assert.Equal(typeof(KeywordIntentSlice), type);
    }

    [Fact]
    public void SliceRegistry_ScanAssembly_DiscoversOpenAiStubProvider()
    {
        var registry = new SliceRegistry();
        registry.ScanAssembly(typeof(OpenAiStubIntentSlice).Assembly);

        var type = registry.Resolve("openai-stub");

        Assert.NotNull(type);
        Assert.Equal(typeof(OpenAiStubIntentSlice), type);
    }

    [Fact]
    public void SliceRegistry_ManualRegistration_WorksForBothProviders()
    {
        var registry = new SliceRegistry();
        registry.Register("keyword", typeof(KeywordIntentSlice));
        registry.Register("openai-stub", typeof(OpenAiStubIntentSlice));

        Assert.Equal(typeof(KeywordIntentSlice), registry.Resolve("keyword"));
        Assert.Equal(typeof(OpenAiStubIntentSlice), registry.Resolve("openai-stub"));
        Assert.Equal(2, registry.RegisteredProviders.Count);
    }

    // ── IntentResult record ───────────────────────────────────────────────────

    [Fact]
    public void IntentResult_EqualityByValue()
    {
        var r1 = new IntentResult("movie", "The Matrix");
        var r2 = new IntentResult("movie", "The Matrix");

        Assert.Equal(r1, r2);
    }

    [Fact]
    public void IntentResult_InequalityOnDifferentFields()
    {
        var r1 = new IntentResult("movie", "The Matrix");
        var r2 = new IntentResult("book",  "The Matrix");

        Assert.NotEqual(r1, r2);
    }
}
