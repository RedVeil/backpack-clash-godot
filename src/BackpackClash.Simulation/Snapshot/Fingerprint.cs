using System.Text.Json;

namespace BackpackClash.Simulation.Snapshot;

public static class Fingerprint
{
    public static string ContentFingerprint(JsonElement content) =>
        Sha256Hex.Hash(CanonicalJson.Encode(content));

    public static string BalanceConfigFingerprint(JsonElement config) =>
        Sha256Hex.Hash(CanonicalJson.Encode(config));
}