using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace BackpackClash.Simulation.Snapshot;

/// <summary>SHA-256 hex of UTF-8 text; port of <c>src/snapshot/hash.ts</c>.</summary>
public static class Sha256Hex
{
    public static string Hash(string text)
    {
        var data = Encoding.UTF8.GetBytes(text);
        var hash = SHA256.HashData(data);
        var sb = new StringBuilder(hash.Length * 2);
        foreach (var b in hash)
            sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }
}