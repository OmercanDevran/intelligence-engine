using IntelligenceEngine.Core.Registry;

namespace IntelligenceEngine.Slices.Intent;

/// <summary>
/// Stub intent provider that returns a fixed <see cref="IntentResult"/> without
/// making any network calls. Useful for unit testing and local development.
/// </summary>
[SlicePlugin("openai-stub", DisplayName = "OpenAI Stub Intent Classifier")]
public sealed class OpenAiStubIntentSlice : IIntentSlice
{
    private readonly IntentResult _fixedResult;

    /// <summary>
    /// Creates an instance with a default fixed result
    /// (<c>AssetType = "movie"</c>, <c>CanonicalQuery = "stub query"</c>).
    /// </summary>
    public OpenAiStubIntentSlice()
        : this(new IntentResult("movie", "stub query"))
    {
    }

    /// <summary>
    /// Creates an instance that always returns <paramref name="fixedResult"/>.
    /// </summary>
    public OpenAiStubIntentSlice(IntentResult fixedResult)
    {
        ArgumentNullException.ThrowIfNull(fixedResult);
        _fixedResult = fixedResult;
    }

    /// <inheritdoc />
    public Task<IntentResult> ExecuteAsync(
        string input,
        CancellationToken cancellationToken = default)
        => Task.FromResult(_fixedResult);
}
