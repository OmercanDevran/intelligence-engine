using System.Collections.Concurrent;
using System.Reflection;

namespace IntelligenceEngine.Core.Registry;

/// <summary>
/// Thread-safe implementation of <see cref="ISliceRegistry"/>.
/// Supports both explicit registration and assembly-scanning via
/// <see cref="SlicePluginAttribute"/>.
/// </summary>
public sealed class SliceRegistry : ISliceRegistry
{
    private readonly ConcurrentDictionary<string, Type> _map = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public IReadOnlyCollection<string> RegisteredProviders => _map.Keys.ToArray();

    /// <inheritdoc />
    public void Register(string provider, Type sliceType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentNullException.ThrowIfNull(sliceType);
        _map[provider.ToLowerInvariant()] = sliceType;
    }

    /// <inheritdoc />
    public Type? Resolve(string provider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        return _map.TryGetValue(provider.ToLowerInvariant(), out var type) ? type : null;
    }

    /// <summary>
    /// Scans <paramref name="assembly"/> for types decorated with
    /// <see cref="SlicePluginAttribute"/> and registers them automatically.
    /// </summary>
    public void ScanAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        foreach (var type in assembly.GetExportedTypes())
        {
            var attr = type.GetCustomAttribute<SlicePluginAttribute>();
            if (attr is not null)
            {
                Register(attr.Provider, type);
            }
        }
    }
}
