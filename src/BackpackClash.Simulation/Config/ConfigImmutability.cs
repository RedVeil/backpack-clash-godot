using System.Collections.Immutable;

namespace BackpackClash.Simulation.Config;

internal static class ConfigImmutability
{
    public static ImmutableDictionary<string, TValue> Freeze<TValue>(
        IDictionary<string, TValue> source) =>
        source.ToImmutableDictionary(StringComparer.Ordinal);

    public static ImmutableArray<T> Freeze<T>(IEnumerable<T> source) =>
        source.ToImmutableArray();

    public static IReadOnlyDictionary<string, TValue> FreezeReadOnly<TValue>(
        IDictionary<string, TValue> source) =>
        Freeze(source);
}