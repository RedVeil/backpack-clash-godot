using System.Text.RegularExpressions;

namespace BackpackClash.Simulation.Rng;

public static class RngAlgorithm
{
    public const string Mulberry32V1 = "mulberry32-1";
}

/// <summary>Deterministic PRNG; port of <c>src/sim/rng.ts</c>.</summary>
public sealed class Mulberry32Rng
{
    private static readonly Regex SeedText = new(
        $"^{Regex.Escape(RngAlgorithm.Mulberry32V1)}:(\\d{{1,10}})$",
        RegexOptions.CultureInvariant);

    private uint _state;
    public string Seed { get; }

    public Mulberry32Rng(string seed)
    {
        Seed = FormatSeed(ParseSeedState(seed));
        _state = ParseSeedState(Seed);
    }

    public static string DefaultRunSeed => FormatSeed(1);

    public static string FormatSeed(uint state)
    {
        if (state > 0xFFFFFFFFu)
            throw new ArgumentOutOfRangeException(nameof(state), "RNG state must be a uint32.");
        return $"{RngAlgorithm.Mulberry32V1}:{state}";
    }

    public static uint ParseSeedState(string seed)
    {
        var match = SeedText.Match(seed);
        if (!match.Success)
            throw new ArgumentException($"Seed must look like {RngAlgorithm.Mulberry32V1}:<uint32>.", nameof(seed));
        if (!ulong.TryParse(match.Groups[1].Value, out var value) || value > 0xFFFFFFFFu)
            throw new ArgumentException($"Seed state is outside uint32: {seed}", nameof(seed));
        return (uint)value;
    }

    public uint NextUint32()
    {
        var stepped = StepMulberry32(_state);
        _state = stepped.State;
        return stepped.Value;
    }

    public double NextFloat() => NextUint32() / 4294967296.0;

    public Mulberry32Rng Derive(string label)
    {
        if (string.IsNullOrEmpty(label))
            throw new ArgumentException("A derived stream needs a label.", nameof(label));
        return new Mulberry32Rng(DeriveSeed(Seed, label));
    }

    public static string DeriveSeed(string seed, string label)
    {
        if (string.IsNullOrEmpty(label))
            throw new ArgumentException("A derived stream needs a label.", nameof(label));
        var mixed = Mix32(ParseSeedState(seed), Fnv1A(label));
        return FormatSeed(mixed);
    }

    public static string BattleSeed(string runSeed, int round)
    {
        if (round < 1)
            throw new ArgumentOutOfRangeException(nameof(round), "Battle round must be a positive integer.");
        return DeriveSeed(runSeed, $"battle:{round}");
    }

    private static (uint State, uint Value) StepMulberry32(uint state)
    {
        var t = unchecked((int)(state + 0x6d2b79f5));
        var next = (uint)t;
        t = unchecked(Int32Mul(t ^ (t >>> 15), t | 1));
        t = unchecked(t ^ (t + Int32Mul(t ^ (t >>> 7), t | 61)));
        return (next, (uint)(t ^ (t >>> 14)));
    }

    private static uint Mix32(uint state, uint salt)
    {
        var z = unchecked(state + salt + 0x9e3779b9);
        z = unchecked((uint)Int32Mul((int)(z ^ (z >>> 16)), unchecked((int)0x7feb352d)));
        z = unchecked((uint)Int32Mul((int)(z ^ (z >>> 15)), unchecked((int)0x846ca68b)));
        return z ^ (z >>> 16);
    }

    private static int Int32Mul(int a, int b) => unchecked((int)((uint)a * (uint)b));

    private static uint Fnv1A(string text)
    {
        uint hash = 0x811c9dc5;
        foreach (var ch in text)
        {
            hash ^= ch;
            hash = unchecked((uint)Int32Mul((int)hash, 0x01000193));
        }
        return hash;
    }
}