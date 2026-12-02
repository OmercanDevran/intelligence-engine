namespace IntelligenceEngine.Core.Registry;

/// <summary>
/// Registry that maps provider names to their registered slice types.
/// </summary>
public interface ISliceRegistry
{
    /// <summary>Register a slice type for a provider.</summary>
    void Register(string provider, Type sliceType);

    /// <summary>Resolve the slice type registered for the given provider.</summary>
    /// <returns>The registered <see cref="Type"/>, or <c>null</c> if not found.</returns>
    Type? Resolve(string provider);

    /// <summary>Returns all registered provider names.</summary>
    IReadOnlyCollection<string> RegisteredProviders { get; }
}
